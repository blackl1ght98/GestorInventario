using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal;
using GestorInventario.Application.Interfaces.Payments;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Infrastructure.ExternalServices.Common;
using GestorInventario.Infrastructure.ExternalServices.Request;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Paypal.Order;

public class PaypalOrderTrackingService : IPaypalOrderTrackingService
{
    private readonly ILogger<PaypalOrderTrackingService> _logger;
    private readonly IPayPalHttpClient _paypal;

    public PaypalOrderTrackingService(
        ILogger<PaypalOrderTrackingService> logger,
        IPayPalHttpClient paypal)
    {
        _logger = logger;
        _paypal = paypal;
    }

    public async Task<OperationResult<string>>
        AddTrackingAsync(
            string paymentId,
            string captureId,
            Carrier carrier,
            List<TrackingItemDto> items)
    {
        try
        {
            var trackingNumber = GenerarNumeroSeguimiento();

            var trackingInfo = new PayPalTrackingInfoRequest
            {
                CaptureId = captureId,
                TrackingNumber = trackingNumber,
                Carrier = carrier,
                NotifyPayer = true,
                Items = items.Select(i => new TrackingItems
                {
                    Name = i.Name,
                    Sku = i.Sku,
                    Quantity = i.Quantity,
                    Upc = new Upc
                    {
                        Type = i.BarcodeType,
                        Code = i.BarcodeCode
                    },
                    ImageUrl = i.ImageUrl,
                    Url = i.Url
                }).ToList()
            };

            var respuesta = await _paypal.ExecutePayPalRequestAsync<string>(
                HttpMethod.Post,
                $"v2/checkout/orders/{paymentId}/track",
                trackingInfo,
                describeError: (status, body) => $"Error al establecer el seguimiento: {status} - {body}");

            if (!respuesta.Success)
                return OperationResult<string>.Fail(respuesta.Message);

            return OperationResult<string>.Ok(trackingNumber, "Informacion de envio agregada con exito");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al agregar seguimiento en PayPal");
            return OperationResult<string>.Fail("Ocurrio un error al agregar seguimiento");
        }
    }

    private string GenerarNumeroSeguimiento()
    {
        string prefijo = "PKG";
        string fecha = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        string aleatorio = Random.Shared.Next(1000, 9999).ToString();
        return $"{prefijo}-{fecha}-{aleatorio}";
    }
}