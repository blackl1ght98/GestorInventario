using GestorInventario.Application.DTOS.Orders;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.OrderRepository
{
    public class OrderRepository : IOrderRepository
    {
        private readonly GestorInventarioContext _context;                   
              
     
        public OrderRepository(GestorInventarioContext context)
        {
            _context = context;      
                  
         
        }
        public async Task<Pedidos> ObtenerNumeroPedido(string numPedido) =>
            await _context.Pedidos.Include(x => x.PayPalPaymentCaptures)
                .FirstOrDefaultAsync(p => p.NumeroPedido == numPedido);
        public async Task<Pedidos?> ObtenerPedidoPendienteUsuarioAsync(int usuarioId)
        {
            return await _context.Pedidos
                .Where(p => p.IdUsuario == usuarioId &&
                            p.EstadoPedido == EstadoPedido.Pendiente.ToString())
                .OrderByDescending(p => p.FechaPedido)
                
                .FirstOrDefaultAsync();
        }
        public async Task<List<DetallePedido>> ObtenerDetallesPedidoAsync(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ConProducto().ToListAsync();
        private IQueryable<Pedidos> PedidosConRelaciones() => _context.Pedidos
            .Include(dp => dp.DetallePedido).ThenInclude(p => p.Producto)
            .Include(u => u.IdUsuarioNavigation)
            .Include(x => x.PayPalPaymentCaptures);

        public IQueryable<Pedidos> ObtenerPedidos() => PedidosConRelaciones();

        public IQueryable<Pedidos> ObtenerPedidoUsuario(int userId) =>
            PedidosConRelaciones().Where(p => p.IdUsuario == userId);

        public async Task<DetallePedido> ObtenerDetallePorIdAsync(int id)
        {
            var detalle = await _context.DetallePedido.FirstOrDefaultAsync(x => x.Id == id);
            return detalle;
        }
        public async Task<Pedidos> ObtenerPedidoConProductoAsync(int id)=> 
             await _context.Pedidos.Include(d=>d.DetallePedido)
                 .ThenInclude(p=>p.Producto).FirstOrDefaultAsync(p => p.Id == id);
       
        /// <summary>Carga el pedido con lo necesario para borrarlo, sin productos.</summary>
        public async Task<Pedidos?> ObtenerPedidoParaEliminarAsync(int id) =>
            await _context.Pedidos
                .Include(p => p.DetallePedido)
                .Include(p => p.PayPalPaymentCaptures)
                .FirstOrDefaultAsync(p => p.Id == id);
        public async Task<Pedidos> ObtenerPedidoPorIdAsync(int id) => await _context.Pedidos.FirstOrDefaultAsync(x => x.Id == id);
        public async Task<Pedidos> ObtenerPedidoConCapturasAsync(int id) => await _context.Pedidos.Include(x=>x.PayPalPaymentCaptures).FirstOrDefaultAsync(x => x.Id == id);
        public async Task<List<PayPalPaymentCaptures>> ObtenerCapturasPorPedidoAsync(int pedidoId) =>
            await _context.PayPalPaymentCaptures
                .Where(c => c.PedidoId == pedidoId)
                .ToListAsync();

        public async Task<int?> ObtenerPedidoIdPorPaymentIdAsync(string paymentId) =>
            await _context.PayPalPaymentCaptures
                .Where(c => c.PaymentId == paymentId)
                .Select(c => (int?)c.PedidoId)
                .FirstOrDefaultAsync();
       
        public async Task<DetallePedido> ObtenerDetalleParaReembolsoAsync(int detallePedidoId)
        {     
                var detalle = await _context.DetallePedido
                    .Include(dp => dp.Producto)
                    .Include(dp => dp.Pedido)
                    .ThenInclude(x => x.PayPalPaymentCaptures)
                    .FirstOrDefaultAsync(dp => dp.Id == detallePedidoId);
                return detalle;
         
        }
        public async Task<OperationResult<Pedidos>> AgregarPedidoAsync(Pedidos pedido) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(pedido), pedido);

        public async Task<OperationResult<Pedidos>> ActualizarPedidoAsync(Pedidos pedido) =>
            await _context.ExecuteWriteAsync(() => _context.UpdateEntityAsync(pedido), pedido);

        public async Task<OperationResult<DetallePedido>> ActualizarDetallePedidoAsync(DetallePedido pedido) =>
            await _context.ExecuteWriteAsync(() => _context.UpdateEntityAsync(pedido), pedido);

        public async Task<OperationResult<DetallePedido>> AgregarDetallePedidoAsync(DetallePedido pedido) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(pedido), pedido);

        public async Task<OperationResult<DetallePedido>> EliminarDetallePedidoAsync(DetallePedido pedido) =>
            await _context.ExecuteWriteAsync(() => _context.DeleteEntityAsync(pedido), pedido);
        public async Task<OperationResult<string>> EliminarCarritoAsync(Pedidos pedido)
        {
            // Si los detalles no vienen cargados, los buscamos primero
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
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var entregados = EstadoPedido.Entregado.ToString();

            var resumen = await _context.Pedidos
                .Where(p => !p.EsCarrito)
                .GroupBy(p => 1)
                .Select(g => new DashboardResumenDto
                {
                    PedidosPagados = g.Count(p => p.EstadoPedido == EstadoPedido.Pagado.ToString()),
                    PedidosDevueltos = g.Count(p => p.EstadoPedido == EstadoPedido.Rembolsado.ToString()),
                    PedidosEntregados = g.Count(p => p.EstadoPedido == entregados),
                    PedidosCancelados = g.Count(p => p.EstadoPedido == EstadoPedido.Cancelado.ToString()),
                    PedidosHoy = g.Count(p => p.FechaPedido >= hoy),
                    PedidosEsteMes = g.Count(p => p.FechaPedido >= inicioMes),
                    IngresosTotales = g.Where(p => p.EstadoPedido == entregados)
                        .Sum(p => (decimal?)p.Total) ?? 0,
                    IngresosMesActual = g.Where(p => p.EstadoPedido == entregados && p.FechaPedido >= inicioMes)
                        .Sum(p => (decimal?)p.Total) ?? 0,
                    TicketPromedio = g.Where(p => p.EstadoPedido == entregados)
                        .Average(p => (decimal?)p.Total) ?? 0
                })
                .FirstOrDefaultAsync();

            return resumen ?? new DashboardResumenDto();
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