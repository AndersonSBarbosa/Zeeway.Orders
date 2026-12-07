namespace Zeeway.Pedidos.Application.Abstractions.Payments;

public interface IPagamentoGatewayClient
{
    Task<string> CreatePagamentoAsync(
        Guid pedidoId,
        decimal valor,
        string emailCliente,
        CancellationToken cancellationToken);
}
