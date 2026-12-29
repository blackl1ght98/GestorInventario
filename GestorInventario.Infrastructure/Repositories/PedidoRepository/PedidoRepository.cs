using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.PedidoRepository
{
    public class PedidoRepository : IPedidoRepository
    {
        private readonly GestorInventarioContext _context;


        public PedidoRepository(GestorInventarioContext context)
        {
            _context = context;
        }

        public async Task<Pedidos?> ObtenerNumeroPedidoAsync(string numPedido) =>
            await _context.Pedidos.Include(x => x.PayPalPaymentCaptures)
                .FirstOrDefaultAsync(p => p.NumeroPedido == numPedido);

        public async Task<Pedidos?> ObtenerPedidoPendienteUsuarioAsync(int usuarioId)
        {
            return await _context.Pedidos
                .Where(p => p.IdUsuario == usuarioId && p.EstadoPedido == EstadoPedido.Pendiente.ToString())
                .OrderByDescending(p => p.FechaPedido)
                .FirstOrDefaultAsync();
        }

        public async Task<List<DetallePedido>> ObtenerDetallesConProductoAsync(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ConProducto().ToListAsync();

        private IQueryable<Pedidos> PedidosConRelaciones() => _context.Pedidos
            .Include(dp => dp.DetallePedido).ThenInclude(p => p.Producto)
            .Include(u => u.IdUsuarioNavigation)
            .Include(x => x.PayPalPaymentCaptures);

        public IQueryable<Pedidos> ObtenerPedidos() => PedidosConRelaciones();

        public IQueryable<Pedidos> ObtenerPedidoUsuario(int userId) =>
            PedidosConRelaciones().Where(p => p.IdUsuario == userId);

        public async Task<DetallePedido?> ObtenerDetallePorIdAsync(int id)
        {
            var detalle = await _context.DetallePedido.FirstOrDefaultAsync(x => x.Id == id);
            return detalle;
        }

        public async Task<Pedidos?> ObtenerPedidoConProductoAsync(int id) =>
            await _context.Pedidos.Include(d => d.DetallePedido)
                .ThenInclude(p => p.Producto).FirstOrDefaultAsync(p => p.Id == id);

        /// <summary>Carga el pedido con lo necesario para borrarlo, sin productos.</summary>
        public async Task<Pedidos?> ObtenerPedidoParaEliminarAsync(int id) =>
            await _context.Pedidos
                .Include(p => p.DetallePedido)
                .Include(p => p.PayPalPaymentCaptures)
                .FirstOrDefaultAsync(p => p.Id == id);

        public async Task<Pedidos?> ObtenerPedidoPorIdAsync(int id) =>
            await _context.Pedidos.FirstOrDefaultAsync(x => x.Id == id);

        public async Task<Pedidos?> ObtenerPedidoConCapturasAsync(int id) => await _context.Pedidos
            .Include(x => x.PayPalPaymentCaptures).FirstOrDefaultAsync(x => x.Id == id);

        public async Task<List<PayPalPaymentCaptures>> ObtenerCapturasPorPedidoAsync(int pedidoId) =>
            await _context.PayPalPaymentCaptures
                .Where(c => c.PedidoId == pedidoId)
                .ToListAsync();

        public async Task<int?> ObtenerPedidoIdPorPaymentIdAsync(string paymentId) =>
            await _context.PayPalPaymentCaptures
                .Where(c => c.PaymentId == paymentId)
                .Select(c => (int?)c.PedidoId)
                .FirstOrDefaultAsync();

        public async Task<DetallePedido?> ObtenerDetalleParaReembolsoAsync(int detallePedidoId)
        {
            var detalle = await _context.DetallePedido
                .Include(dp => dp.Producto)
                .Include(dp => dp.Pedido)
                .ThenInclude(x => x.PayPalPaymentCaptures)
                .FirstOrDefaultAsync(dp => dp.Id == detallePedidoId);
            return detalle;
        }

        public async Task<OperationResult<Pedidos>> AgregarPedidoAsync(Pedidos pedido)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(pedido);
                return OperationResult<Pedidos>.Ok();
            });
        }


        public async Task<OperationResult<Pedidos>> ActualizarPedidoAsync(Pedidos pedido)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.UpdateEntityAsync(pedido);
                return OperationResult<Pedidos>.Ok();
            });
        }


        public async Task<OperationResult<DetallePedido>> ActualizarDetallePedidoAsync(DetallePedido pedido)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.UpdateEntityAsync(pedido);
                return OperationResult<DetallePedido>.Ok();
            });
        }


        public async Task<OperationResult<DetallePedido>> AgregarDetallePedidoAsync(DetallePedido pedido)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(pedido);
                return OperationResult<DetallePedido>.Ok();
            });
        }


        public async Task<OperationResult<DetallePedido>> EliminarDetallePedidoAsync(DetallePedido pedido)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.DeleteEntityAsync(pedido);
                return OperationResult<DetallePedido>.Ok();
            });
        }
     

        public async Task<OperationResult<string>> EliminarCarritoAsync(Pedidos pedido)
        {
            if (pedido.DetallePedido == null || !pedido.DetallePedido.Any())
            {
                pedido.DetallePedido = await _context.DetallePedido
                    .Where(dp => dp.PedidoId == pedido.Id)
                    .ToListAsync();
            }

            await _context.DeleteWithChildrenAsync(pedido, pedido.DetallePedido);

            return OperationResult<string>.Ok("Pedido eliminado con exito");
        }

        public async Task<bool> ConvertirCarritoEnPedidoAsync(Pedidos pedido)
        {
            var filas = await _context.Pedidos
                .Where(p => p.Id == pedido.Id && p.EsCarrito)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.NumeroPedido, pedido.NumeroPedido)
                    .SetProperty(p => p.FechaPedido, pedido.FechaPedido)
                    .SetProperty(p => p.EstadoPedido, pedido.EstadoPedido)
                    .SetProperty(p => p.EsCarrito, false)
                    .SetProperty(p => p.Subtotal, pedido.Subtotal)
                    .SetProperty(p => p.Iva, pedido.Iva)
                    .SetProperty(p => p.Total, pedido.Total)
                    .SetProperty(p => p.Currency, pedido.Currency));

            return filas == 1;
        }

        public async Task<List<DetallePedido>> ObtenerDetallesPorPedidoAsync(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ToListAsync();

        public async Task<List<Pedidos>> ObtenerTodosLosPendientesAntiguosAsync(DateTime limiteTiempo)
        {
            return await _context.Pedidos
                .Include(p => p.DetallePedido)
                .Where(p => p.EstadoPedido == EstadoPedido.Pendiente.ToString()
                            && p.FechaPedido <= limiteTiempo)
                .ToListAsync();
        }

        public async Task<DashboardResumenDto> ObtenerResumenDashboardAsync()
        {
            var hoy = DateTime.Today;
            var finHoy = hoy.AddDays(1);
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var finMes = inicioMes.AddMonths(1);

            var pedidos = _context.Pedidos.Where(p => !p.EsCarrito);
            var entregados = pedidos.Where(p => p.EstadoPedido == EstadoPedido.Entregado.ToString());

            // Ingresos = importe cobrado y no devuelto. Incluye pagados, enviados,
            // entregados y los que tienen reembolso parcial (cobra por las líneas
            // no devueltas). Excluye cancelados, totalmente reembolsados y carritos.
            var pedidosConIngreso = await pedidos
                .Where(p =>
                    p.EstadoPedido == EstadoPedido.Pagado.ToString() ||
                    p.EstadoPedido == EstadoPedido.Enviado.ToString() ||
                    p.EstadoPedido == EstadoPedido.Entregado.ToString() ||
                    p.EstadoPedido == EstadoPedido.RembolsoParcial.ToString())
                .Select(p => new { p.Id, p.Total, p.FechaPedido })
                .ToListAsync();

            // Solo se restan los reembolsos aprobados: una solicitud EnRevision
            // todavía no ha devuelto dinero y no debe afectar al dashboard.
            var reembolsos = await _context.LogRembolso
                .Where(r => r.EstadoRembolso == EstadoRembolso.Aprobado.ToString())
                .GroupBy(r => r.PedidoId)
                .Select(g => new { PedidoId = g.Key, Monto = g.Sum(r => r.MontoRembolsado) })
                .ToListAsync();

            var rembolsadoPorPedido = reembolsos.ToDictionary(r => r.PedidoId, r => r.Monto);
            var importes = pedidosConIngreso
                .Select(p => new
                {
                    p.FechaPedido,
                    Importe = p.Total - (rembolsadoPorPedido.TryGetValue(p.Id, out var devuelto) ? devuelto : 0m)
                })
                .ToList();

            return new DashboardResumenDto
            {
                PedidosPagados = await pedidos.CountAsync(p => p.EstadoPedido == EstadoPedido.Pagado.ToString()),
                PedidosReembolsados =
                    await pedidos.CountAsync(p => p.EstadoPedido == EstadoPedido.Rembolsado.ToString()),
                PedidosEntregados = await entregados.CountAsync(),
                PedidosCancelados = await pedidos.CountAsync(p => p.EstadoPedido == EstadoPedido.Cancelado.ToString()),
                PedidosHoy = await pedidos.CountAsync(p => p.FechaPedido >= hoy && p.FechaPedido < finHoy),
                PedidosEsteMes = await pedidos.CountAsync(p => p.FechaPedido >= inicioMes && p.FechaPedido < finMes),
                IngresosTotales = importes.Sum(i => i.Importe),
                IngresosMesActual = importes.Where(i => i.FechaPedido >= inicioMes && i.FechaPedido < finMes)
                    .Sum(i => i.Importe),
                TicketPromedio = importes.Count > 0 ? importes.Average(i => i.Importe) : 0m
            };
        }

        public async Task EliminarCarritoDevolviendoStockAsync(Pedidos pedido)
        {
            await _context.ExecuteInTransactionAsync(async () =>
            {
                foreach (var detalle in pedido.DetallePedido)
                {
                    await _context.Productos
                        .Where(p => p.Id == detalle.ProductoId)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.Cantidad, p => p.Cantidad + detalle.Cantidad));
                }

                await _context.DeleteWithChildrenAsync(pedido, pedido.DetallePedido);
                return true;
            });
        }
    }
}