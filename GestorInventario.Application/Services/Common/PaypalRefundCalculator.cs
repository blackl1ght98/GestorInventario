using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Shared.Utilities;


namespace GestorInventario.Application.Services.Common
{
    public static class PaypalRefundCalculator
    {
        
        public static OperationResult<ResultadoCalculoRembolsoDto> CalcularMontoDisponibleYEstado(
            PayPalOrderDetailsDto order,
            decimal montoSolicitado,
            string currency)
        {
            try
            {
                var capture = order.Captures.FirstOrDefault()
                              ?? throw new InvalidOperationException("La orden no contiene capturas de pago.");

                if (!string.Equals(currency, capture.Currency, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Moneda solicitada ({currency}) no coincide con la captura ({capture.Currency}).");
                }

                var grossAmount = capture.Amount;
                var refundedAmount = order.Refunds.Sum(r => r.Amount);
                var availableAmount = grossAmount - refundedAmount;

                if (availableAmount <= 0)
                {
                    return OperationResult<ResultadoCalculoRembolsoDto>.Fail(
                        $"No hay fondos disponibles. Bruto: {grossAmount}, Ya reembolsado: {refundedAmount}");
                }

                var finalRefundAmount = Math.Min(montoSolicitado, availableAmount);

                if (finalRefundAmount < montoSolicitado)
                {
                    return OperationResult<ResultadoCalculoRembolsoDto>.Fail(
                        $"Monto solicitado ({montoSolicitado}) excede disponible ({availableAmount}).");
                }

                var estado = finalRefundAmount >= availableAmount && refundedAmount == 0
                    ? "REFUNDED"
                    : "PARTIALLY_REFUNDED";

                return OperationResult<ResultadoCalculoRembolsoDto>.Ok(new ResultadoCalculoRembolsoDto
                {
                    MontoDisponible = availableAmount,
                    MontoReembolso = finalRefundAmount,
                    Estado = estado
                });
            }
            catch (InvalidOperationException ex)
            {
                return OperationResult<ResultadoCalculoRembolsoDto>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                return OperationResult<ResultadoCalculoRembolsoDto>.Fail($"Error inesperado: {ex.Message}");
            }
        }
    }
}
