using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IPedidoRepository
    {
        //Consultas
        IQueryable<Pedidos> ObtenerPedidos();
        IQueryable<Pedidos> ObtenerPedidoUsuario(int userId);     
        Task<Pedidos?> ObtenerPedidoPorIdAsync(int id);
        Task<Pedidos?> ObtenerPedidoPendienteUsuarioAsync(int usuarioId);
        Task<Pedidos?> ObtenerNumeroPedidoAsync(string numPedido);
        Task<List<DetallePedido>> ObtenerDetallesConProductoAsync(int pedidoId);
        Task<List<DetallePedido>> ObtenerDetallesPorPedidoAsync(int pedidoId);
        Task<DetallePedido?> ObtenerDetalleParaReembolsoAsync(int detallePedidoId);
        Task<DetallePedido?> ObtenerDetallePorIdAsync(int id);
        Task<Pedidos?> ObtenerPedidoConCapturasAsync(int id);
        Task<List<PayPalPaymentCaptures>> ObtenerCapturasPorPedidoAsync(int pedidoId);
        Task<int?> ObtenerPedidoIdPorPaymentIdAsync(string paymentId);
        Task<Pedidos?> ObtenerPedidoParaEliminarAsync(int id);
        Task<List<Pedidos>> ObtenerTodosLosPendientesAntiguosAsync(DateTime limiteTiempo);
        Task<DashboardResumenDto> ObtenerResumenDashboardAsync();
        Task<Pedidos?> ObtenerPedidoConProductoAsync(int id);

     
        //Operaciones
        Task<OperationResult<Pedidos>> ActualizarPedidoAsync(Pedidos pedido);
        Task<OperationResult<DetallePedido>> ActualizarDetallePedidoAsync(DetallePedido pedido);
        Task<OperationResult<Pedidos>> AgregarPedidoAsync(Pedidos pedido);
        Task<OperationResult<DetallePedido>> EliminarDetallePedidoAsync(DetallePedido pedido);
        Task<OperationResult<DetallePedido>> AgregarDetallePedidoAsync(DetallePedido detalle); 
        Task<OperationResult<string>> EliminarCarritoAsync(Pedidos pedido);
        Task<bool> ConvertirCarritoEnPedidoAsync(Pedidos pedido);
        Task EliminarCarritoDevolviendoStockAsync(Pedidos pedido);



    }
}
