using Microsoft.Extensions.Logging;
using Zeeway.Pedidos.Domain;
using Zeeway.Pedidos.Application.Abstractions.Payments;
using Zeeway.Pedidos.Application.Abstractions.Persistence;
using Zeeway.Pedidos.Application.Interface;

namespace Zeeway.Pedidos.Application;

public sealed class PedidoService : IPedidoService
{
    private readonly IPedidoRepository _pedidos;
    private readonly IPagamentoGatewayClient _gateway;
    private readonly ILogger<PedidoService> _logger;

    public PedidoService(
        IPedidoRepository pedidos,
        IPagamentoGatewayClient gateway,
        ILogger<PedidoService> logger)
    {
        _pedidos = pedidos;
        _gateway = gateway;
        _logger = logger;
    }

    public async Task<Pedido> CreateAsync(CreatePedidoCommand command, CancellationToken cancellationToken)
    {
        var existing = await _pedidos.GetByIdempotencyKeyAsync(command.IdempotencyKey, cancellationToken);
        if (existing is not null)
            return existing;

        var pedido = new Pedido(
            command.CustomerEmail,
            command.Items.Select(x => new PedidoItem(x.Name, x.Quantity, x.UnitPrice)));
        var creation = await _pedidos.CreateAsync(
            pedido,
            new IdempotencyRecord(command.IdempotencyKey, pedido.Id),
            cancellationToken);
        if (!creation.Created)
            return creation.Pedido;

        string pagamentoId;
        try
        {
            pagamentoId = await _gateway.CreatePagamentoAsync(
                pedido.Id,
                pedido.ValorTotal,
                pedido.EmailCliente,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao criar pagamento para o pedido {PedidoId}", pedido.Id);
            return pedido;
        }

        pedido.SetPagamentoId(pagamentoId);
        await _pedidos.SaveChangesAsync(cancellationToken);
        return pedido;
    }

    public Task<Pedido?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return _pedidos.GetByIdAsync(id, cancellationToken);
    }

    public async Task<PagedPedidos> ListAsync(
        PedidoStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 100) pageSize = 20;

        return await _pedidos.ListAsync(status, page, pageSize, cancellationToken);
    }
}
