using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaymentService
    {
        Task<OperationResult<string>> PagarAsync(string moneda, int userId);

        Task<OperationResult<string>> ProcesarRembolsoAsync(
            PayPalOrderDetailsDto detalles,
            int usuarioActual,
            RefundFormDto form,
            int pedidoId,
            string emailCliente);      
        Task<OperationResult<string>> ReintentarPagoAsync(int pedidoId);
    }
}
