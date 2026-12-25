using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPedidoService
    {
        Task<OperationResult<string>> EliminarPedidoAsync(int Id);

        Task<OperationResult<string>> SincronizarDetallePagoAsync(string id, int pedidoId);
    
        Task<OperationResult<int>> RegistrarCapturaYMarcarPedidoPagadoAsync(
            PaymentCapturedDto capture, string paymentId);

        Task<OperationResult<string>> AgregarInfoTrackingAsync(int pedidoId, string tracking, string carrier);
        Task<OperationResult<PedidoDetalleDto>> ObtenerDetallesPedidoAsync(int id);
        Task<OperationResult<string>> CancelarPedidoAsync(int pedidoId);
        Task<OperationResult<string>> ConfirmarEntregaAsync(int pedidoId);
    }
}
