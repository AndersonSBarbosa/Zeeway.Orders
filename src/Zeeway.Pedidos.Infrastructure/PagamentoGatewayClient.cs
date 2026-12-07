using System.Net.Http.Json;
using Zeeway.Pedidos.Application.Abstractions.Payments;
using Zeeway.Pedidos.Infrastructure.Model;

namespace Zeeway.Pedidos.Infrastructure;

public sealed class PagamentoGatewayClient : IPagamentoGatewayClient
{
    private readonly HttpClient _httpClient;

    public PagamentoGatewayClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<string> CreatePagamentoAsync(
        Guid pedidoId,
        decimal valor,
        string emailCliente,
        CancellationToken cancellationToken)
    {
        var request = new CreatePagamentoRequest(pedidoId, valor, emailCliente);
        using var response = await _httpClient.PostAsJsonAsync("/payments", request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreatePagamentoResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Gateway de pagamento retornou uma resposta vazia.");
        return result.PagamentoId;
    }
}
