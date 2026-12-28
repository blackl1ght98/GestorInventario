using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaypalRefundService
    {
        Task<OperationResult<(string RefundId, decimal AmountRefunded)>>
            RefundCaptureAsync(
                string captureId,
                decimal amount,
                string currency,
                string? nota = null);

        Task<bool> VerificarReembolsoExistenteAsync(
            PayPalOrderDetailsDto orderDetails,
            decimal monto);
        string? ObtenerRefundIdPorMonto(
            PayPalOrderDetailsDto orderDetails,
            decimal monto);
    }
}