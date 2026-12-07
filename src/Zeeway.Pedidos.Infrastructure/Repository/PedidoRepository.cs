using Microsoft.EntityFrameworkCore;
using Zeeway.Pedidos.Application.Abstractions.Persistence;
using Zeeway.Pedidos.Application.Interface;
using Zeeway.Pedidos.Domain;
using Zeeway.Pedidos.Infrastructure.db;

namespace Zeeway.Pedidos.Infrastructure.Repository;

public sealed class PedidoRepository : IPedidoRepository
{
    private readonly PedidosDbContext _db;

    public PedidoRepository(PedidosDbContext db) => _db = db;

    public async Task<Pedido?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken)
    {
        var record = await _db.IdempotencyRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Key == key, cancellationToken);
        return record is null
            ? null
            : await GetByIdAsync(record.PedidoId, cancellationToken);
    }

    public async Task<PedidoCreationResult> CreateAsync(
        Pedido pedido,
        IdempotencyRecord idempotencyRecord,
        CancellationToken cancellationToken)
    {
        _db.Pedidos.Add(pedido);
        _db.IdempotencyRecords.Add(idempotencyRecord);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return new PedidoCreationResult(pedido, Created: true);
        }
        catch (DbUpdateException)
        {
            foreach (var entry in _db.ChangeTracker.Entries()
                         .Where(entry => entry.State == EntityState.Added)
                         .ToArray())
            {
                entry.State = EntityState.Detached;
            }

            var winner = await GetByIdempotencyKeyAsync(idempotencyRecord.Key, cancellationToken);
            if (winner is null)
                throw;

            return new PedidoCreationResult(winner, Created: false);
        }
    }

    public Task<Pedido?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _db.Pedidos
            .Include(x => x.Items)
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<PagedPedidos> ListAsync(
        PedidoStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = _db.Pedidos.Include(x => x.Items).AsNoTracking();
        if (status.HasValue)
            query = query.Where(x => x.Status == status.Value);

        var total = await query.CountAsync(cancellationToken);
        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
        var pedidos = await query.OrderByDescending(x => x.DataCreated)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedPedidos(pedidos, page, pageSize, total);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _db.SaveChangesAsync(cancellationToken);
    }
}
