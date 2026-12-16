using GestorInventario.Application.DTOS.Checkout;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.Common;
using GestorInventario.Infrastructure.ExternalServices.Common;
using GestorInventario.Infrastructure.ExternalServices.Request;
using GestorInventario.Infrastructure.ExternalServices.Response;
using GestorInventario.Infrastructure.Helpers;
using GestorInventario.Infrastructure.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Paypal.Order
{
    public class PaypalOrderService : IPaypalOrderService
    {
        private readonly ILogger<PaypalOrderService> _logger;
        private readonly IPayPalHttpClient _paypal;

        public PaypalOrderService(ILogger<PaypalOrderService> logger,
            IPayPalHttpClient paypal)
        {
            _logger = logger;
            _paypal = paypal;
        }

        #region Crear orden

        public async Task<OperationResult<CreateOrderResultDto>> CreateOrderWithPaypalAsync(CheckoutDto pagar)
        {
            try
            {
                var order = BuildOrder(pagar);

                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    "v2/checkout/orders",
                    order,
                    describeError: (status, body) => $"Error al crear orden: {status} - {body}");

                if (!respuesta.Success)
                    return OperationResult<CreateOrderResultDto>.Fail(respuesta.Message);

                var responseBody = respuesta.Unwrap();

                var createdPayment = JsonConvert.DeserializeObject<PayPalOrderResponse>(responseBody);
                if (createdPayment == null || string.IsNullOrEmpty(createdPayment.Id))
                    return OperationResult<CreateOrderResultDto>.Fail(
                        "Respuesta de creación de orden vacía o inválida");

                var approvalUrl = createdPayment.Links?
                    .FirstOrDefault(x => x.Rel is "payer-action" or "approve")
                    ?.Href;

                if (string.IsNullOrEmpty(approvalUrl))
                    return OperationResult<CreateOrderResultDto>.Fail(
                        "PayPal no devolvió URL de aprobación");

                var dto = new CreateOrderResultDto
                {
                    OrderId = createdPayment.Id,
                    ApprovalUrl = approvalUrl,
                    Status = createdPayment.Status
                };

                return OperationResult<CreateOrderResultDto>.Ok(dto, "URL a la que redirigir");
            }
            catch (Exception ex)
            {
                return OperationResult<CreateOrderResultDto>.Fail(
                    $"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        private CreateOrderRequest BuildOrder(CheckoutDto pagar)
        {
            var itemsParaPayPal = pagar.Items.ConvertAll(item =>
            {
            
                decimal precioUnitario = item.Price;

          
                decimal impuestoPorUnidad = CalculadoraFiscal.CalcularIvaUnitario(precioUnitario);

                return new Item
                {
                    Name = item.Name,
                    Description = item.Description,
                    Quantity = item.Quantity,
                    UnitAmount = new Money
                    {
                        Value = PayPalFormatter.FormatearPayPal(precioUnitario),
                        CurrencyCode = pagar.Currency
                    },
                    Tax = new Money
                    {
                        Value = PayPalFormatter.FormatearPayPal(impuestoPorUnidad),
                        CurrencyCode = pagar.Currency
                    },
                    Sku = item.Sku
                };
            });

            return new CreateOrderRequest
            {
                Intent = "CAPTURE",
                PurchaseUnits = new List<PurchaseUnit>
                {
                    new PurchaseUnit
                    {
                        Amount = new Amount
                        {
                            CurrencyCode = pagar.Currency,
                            Value = PayPalFormatter.FormatearPayPal(pagar.TotalAmount), 
                            Breakdown = new AmountBreakdown
                            {
                                ItemTotal = new Money
                                {
                                    CurrencyCode = pagar.Currency,
                                    Value = PayPalFormatter
                                        .FormatearPayPal(pagar.Subtotal) 
                                },
                                TaxTotal = new Money
                                {
                                    CurrencyCode = pagar.Currency,
                                    Value = PayPalFormatter.FormatearPayPal(pagar.Iva) 
                                },
                                ShippingAmount = new Money
                                {
                                    CurrencyCode = pagar.Currency,
                                    Value = "0.00"
                                }
                            }
                        },
                        Description = "The payment transaction description.",
                        InvoiceId = Guid.NewGuid().ToString(),
                        Items = itemsParaPayPal,
                        Shipping = new Shipping
                        {
                            Name = new OrderShippingName { FullName = pagar.NombreCompleto },
                            Address = new OrderShippingAddress
                            {
                                AddressLine1 = pagar.Line1,
                                AddressLine2 = pagar.Line2 ?? "",
                                City = pagar.Ciudad,
                                State = "ES",
                                PostalCode = pagar.CodigoPostal.ToString(),
                                CountryCode = "ES"
                            }
                        }
                    }
                },
                PaymentSource = new PaymentSource
                {
                    Paypal = new PayPalWallet
                    {
                        ExperienceContext = new ExperienceContext
                        {
                            PaymentMethodPreference = "IMMEDIATE_PAYMENT_REQUIRED",
                            ReturnUrl = pagar.ReturnUrl,
                            CancelUrl = pagar.CancelUrl
                        }
                    }
                }
            };
        }

        #endregion

        #region Capturar el pago (orden)

        public async Task<OperationResult<PayPalOrderDetailsDto>> CapturarPagoAsync(string paymentId)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Post,
                    $"v2/checkout/orders/{paymentId}/capture",
                    rawJsonBody: "{}",
                    describeError: (status, body) => $"Error al capturar: {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<PayPalOrderDetailsDto>.Fail(respuesta.Message);

                var paypalResponse = JsonConvert.DeserializeObject<OrderDetailsResponse>(respuesta.Unwrap());
                if (paypalResponse is null)
                    return OperationResult<PayPalOrderDetailsDto>.Fail(
                        "No se pudo deserializar la respuesta de PayPal");

                var dto = PaypalMappingService.MapToOrderDetailsDto(paypalResponse);
                return OperationResult<PayPalOrderDetailsDto>.Ok(dto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al capturar el pago {PaymentId}", paymentId);
                return OperationResult<PayPalOrderDetailsDto>.Fail($"Ocurrió un error inesperado: {ex.Message}");
            }
        }

        #endregion

        #region Obtener detalles del pago  paypal

        public async Task<OperationResult<PayPalOrderDetailsDto>> ObtenerDetallesPagoEjecutadoAsync(string id)
        {
            try
            {
                var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                    HttpMethod.Get,
                    $"v2/checkout/orders/{id}",
                    describeError: (status, body) =>
                        $"Error al obtener detalles de orden {id}: {status} - {body}");
                if (!respuesta.Success)
                    return OperationResult<PayPalOrderDetailsDto>.Fail(respuesta.Message);

                var paypalResponse = JsonConvert.DeserializeObject<OrderDetailsResponse>(respuesta.Unwrap());
                if (paypalResponse is null)
                    return OperationResult<PayPalOrderDetailsDto>.Fail(
                        "No se pudo deserializar la respuesta de PayPal");

                var dto = PaypalMappingService.MapToOrderDetailsDto(paypalResponse);
                return OperationResult<PayPalOrderDetailsDto>.Ok(dto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al obtener los detalles del pago {OrderId}", id);
                return OperationResult<PayPalOrderDetailsDto>.Fail($"Error inesperado: {ex.Message}");
            }
        }
        #endregion
    }

        
}