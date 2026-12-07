using System.Text.Json.Serialization;

namespace Zeeway.Pedidos.Infrastructure.Model;

internal sealed record CreatePagamentoRequest(
    [property: JsonPropertyName("orderId")] Guid PedidoId,
    decimal Valor,
    string EmailCliente);

internal sealed record CreatePagamentoResponse(
    [property: JsonPropertyName("paymentId")] string PagamentoId,
    string Status);
