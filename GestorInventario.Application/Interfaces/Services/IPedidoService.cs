using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPedidoService
    {
        Task<OperationResult<string>> EliminarPedido(int Id);

        Task<OperationResult<string>> SincronizarDetallePagoAsync(string id, int pedidoId);
    
        Task<OperationResult<int>> RegistrarCapturaYMarcarPedidoPagadoAsync(
            PaymentCapturedDto capture, string paymentId);

        Task<OperationResult<string>> AddInfoTrackingOrder(int pedidoId, string tracking, string carrier);
        Task<OperationResult<DetallePedidoDto>> GetOrderDetailsAsync(int id);
    }
}
