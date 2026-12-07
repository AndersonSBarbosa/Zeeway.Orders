using System.Text.Json;
using Zeeway.Pedidos.Domain;
using Zeeway.Pedidos.Application.Abstractions.Persistence;
using Zeeway.Pedidos.Application.Abstractions.Security;
using Zeeway.Pedidos.Application.Interface;

namespace Zeeway.Pedidos.Application;

public sealed class PagamentoWebhookService : IPagamentoWebhookService
{
    private readonly IPagamentoWebhookRepository _repository;
    private readonly IWebhookSignatureValidator _signatureValidator;

    public PagamentoWebhookService(
        IPagamentoWebhookRepository repository,
        IWebhookSignatureValidator signatureValidator)
    {
        _repository = repository;
        _signatureValidator = signatureValidator;
    }

    public async Task<WebhookProcessingResult> ProcessAsync(
        string body,
        string? signature,
        CancellationToken cancellationToken)
    {
        var signatureStatus = _signatureValidator.Validate(body, signature);
        if (signatureStatus == WebhookSignatureStatus.NotConfigured)
            return WebhookProcessingResult.AssinaturaNaoConfigurada;
        if (signatureStatus != WebhookSignatureStatus.Valid)
            return WebhookProcessingResult.AssinaturaInvalida;

        var payload = TryParsePayload(body);
        if (payload is null)
            return WebhookProcessingResult.PayloadInvalido;

        if (await _repository.EventExistsAsync(payload.EventId, cancellationToken))
            return WebhookProcessingResult.Duplicado;

        var pedido = await _repository.GetPedidoAsync(payload.PedidoId, cancellationToken);
        if (pedido is null)
            return WebhookProcessingResult.EncomendaNaoEncontrada;

        try
        {
            pedido.AplicarPagamentoStatus(payload.Status);
        }
        catch (InvalidOperationException)
        {
            return WebhookProcessingResult.TransicaoDeEstadoInvalida;
        }

        var evento = new PagamentoEventRecord(
            payload.EventId,
            pedido.Id,
            payload.Type,
            DateTimeOffset.UtcNow);

        var saved = await _repository.SaveEventAsync(evento, cancellationToken);
        return saved ? WebhookProcessingResult.Aceite : WebhookProcessingResult.Duplicado;
    }

    private static WebhookPayload? TryParsePayload(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var eventId = GetStringProperty(root, "EventoId", "event_id");
            var pedidoIdValue = GetStringProperty(root, "PedidoId", "order_id");
            var pedidoId = Guid.TryParse(pedidoIdValue, out var parsedPedidoId)
                    ? parsedPedidoId
                    : Guid.Empty;
            var type = GetStringProperty(root, "Tipo", "type");

            if (string.IsNullOrWhiteSpace(eventId) || pedidoId == Guid.Empty || type is null)
                return null;

            var status = type switch
            {
                "payment.approved" => PedidoStatus.Pago,
                "payment.failed" => PedidoStatus.Falha,
                _ => (PedidoStatus?)null
            };
            if (status is null)
                return null;

            return new WebhookPayload(eventId, pedidoId, type, status.Value);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetStringProperty(JsonElement root, string propertyName, string alias)
    {
        if (!root.TryGetProperty(propertyName, out var value)
            && !root.TryGetProperty(alias, out value))
            return null;

        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private sealed record WebhookPayload(
        string EventId,
        Guid PedidoId,
        string Type,
        PedidoStatus Status);
}
