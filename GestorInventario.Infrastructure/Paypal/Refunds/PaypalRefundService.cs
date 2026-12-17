using System.Globalization;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal;
using GestorInventario.Application.Interfaces.Payments;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Infrastructure.ExternalServices.Request;
using GestorInventario.Infrastructure.ExternalServices.Response;
using GestorInventario.Infrastructure.Helpers;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Paypal.Refunds
{
    public class PaypalRefundService : IPaypalRefundService
    {
        private readonly ILogger<PaypalRefundService> _logger;
        private readonly IPayPalHttpClient _paypal;

        public PaypalRefundService(
            ILogger<PaypalRefundService> logger,
            IPayPalHttpClient paypal)
        {
            _logger = logger;
            _paypal = paypal;
        }

        public async Task<OperationResult<(string RefundId, decimal AmountRefunded)>>
            RefundCaptureAsync(
                string captureId,
                decimal amount,
                string currency,
                string? nota = null)
        {
            _logger.LogInformation(
                "Reembolso PayPal -> CaptureId: {CaptureId}, Amount: {Amount} {Currency}",
                captureId, amount, currency);

            if (amount <= 0)
            {
                return OperationResult<(string, decimal)>.Fail(
                    "El importe del reembolso debe ser mayor que cero.");
            }

            var request = BuildRefundRequest(amount, currency, nota ?? "Pedido rembolsado");
            var response = await ExecuteRefundAsync(captureId, request);
            if (!response.Success)
                return OperationResult<(string, decimal)>.Fail(response.Message);

            var refund = response.Unwrap();
            var amountRefunded = decimal.TryParse(
                refund.Amount?.Value,
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : amount;

            return OperationResult<(string, decimal)>.Ok(
                (refund.Id!, amountRefunded), "Reembolso procesado correctamente");
        }

        private PaypalRefundRequest BuildRefundRequest(
            decimal amount,
            string currency,
            string nota)
        {
            return new PaypalRefundRequest
            {
                NotaParaElCliente = nota,
                Amount = new AmountRefundRequest
                {
                    Value = PayPalFormatter.FormatearPayPal(amount),
                    CurrencyCode = currency
                }
            };
        }

        private async Task<OperationResult<PaypalRefundResponse>> ExecuteRefundAsync(
            string captureId,
            PaypalRefundRequest request)
        {
            var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                HttpMethod.Post,
                $"v2/payments/captures/{captureId}/refund",
                request,
                describeError: (status, body) => $"Error PayPal: {status} - {body}");

            if (!respuesta.Success)
                return OperationResult<PaypalRefundResponse>.Fail(respuesta.Message);

            var dto = JsonConvert.DeserializeObject<PaypalRefundResponse>(respuesta.Unwrap());

            return dto is null
                ? OperationResult<PaypalRefundResponse>.Fail("Respuesta de reembolso inválida")
                : OperationResult<PaypalRefundResponse>.Ok(dto);
        }


        public Task<bool> VerificarReembolsoExistenteAsync(
            PayPalOrderDetailsDto orderDetails,
            decimal monto)
        {
            // Buscar en orderDetails.Refunds si ya hay uno con ese Amount
            var existe = orderDetails.Refunds
                .Any(r => r.Amount == monto);

            return Task.FromResult(existe);
        }

        public string? ObtenerRefundIdPorMonto(
            PayPalOrderDetailsDto orderDetails,
            decimal monto)
        {
            return orderDetails.Refunds
                .FirstOrDefault(r => r.Amount == monto)
                ?.RefundId;
        }
    }
}