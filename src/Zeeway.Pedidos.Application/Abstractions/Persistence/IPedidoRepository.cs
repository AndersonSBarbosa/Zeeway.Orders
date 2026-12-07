using Zeeway.Pedidos.Application.Interface;
using Zeeway.Pedidos.Domain;

namespace Zeeway.Pedidos.Application.Abstractions.Persistence;

public interface IPedidoRepository
{
    Task<Pedido?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken);
    Task<PedidoCreationResult> CreateAsync(
        Pedido pedido,
        IdempotencyRecord idempotencyRecord,
        CancellationToken cancellationToken);
    Task<Pedido?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedPedidos> ListAsync(
        PedidoStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed record PedidoCreationResult(Pedido Pedido, bool Created);
