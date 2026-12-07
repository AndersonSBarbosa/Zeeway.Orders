using Zeeway.Pedidos.Domain;

namespace Zeeway.Pedidos.Application.Abstractions.Persistence;

public interface IPagamentoWebhookRepository
{
    Task<bool> EventExistsAsync(string eventId, CancellationToken cancellationToken);
    Task<Pedido?> GetPedidoAsync(Guid pedidoId, CancellationToken cancellationToken);
    Task<bool> SaveEventAsync(PagamentoEventRecord evento, CancellationToken cancellationToken);
}
