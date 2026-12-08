using GestorInventario.Application.DTOS.Orders;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IOrderService
    {
        Task<OperationResult<string>> EliminarPedido(int Id);

        Task<OperationResult<string>> SincronizarDetallePagoAsync(string id, int pedidoId);
    
        Task<OperationResult<int>> RegistrarCapturaYMarcarPedidoPagadoAsync(
            PaymentCapturedDto capture, string paymentId);

        Task<OperationResult<string>> AddInfoTrackingOrder(int pedidoId, string tracking, string carrier);
        Task<OperationResult<DetalleOrdenDto>> GetOrderDetailsAsync(int id);
    }
}
