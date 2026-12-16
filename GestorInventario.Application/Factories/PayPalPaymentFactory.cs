using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Factories;

/// <summary>
/// Construye las entidades de pago que se dejan pendientes de sincronización.
/// Son valores iniciales: después PayPal los completará con los datos reales.
/// </summary>
public static class PayPalPaymentFactory
{
    public static PayPalPaymentDetails CrearDetallePagoPendiente(
        PaymentCapturedDto capture, string paymentId, Pedidos pedido) => new()
    {
        Id = paymentId,
        Intent = "CAPTURE",
        AmountTotal = capture.Total,
        AmountCurrency = capture.Currency,
        AmountItemTotal = capture.Total,
        AmountShipping = 0,
        Description = $"Pedido #{pedido.NumeroPedido} - pendiente de sincronización con PayPal",
        CreateTime = DateTime.UtcNow,
        UpdateTime = DateTime.UtcNow
    };

    public static PayPalPaymentCaptures CrearCapturaConfirmacion(
        PaymentCapturedDto capture, string paymentId, int pedidoId) => new()
    {
        PaymentId = paymentId,
        CaptureId = capture.CaptureId,
        PedidoId = pedidoId,
        Amount = capture.Total,
        Currency = capture.Currency,
        TransactionFeeAmount = 0,
        ReceivableAmount = 0,
        ExchangeRate = 0,
        FinalCapture = false,
        CreateTime = DateTime.UtcNow,
        UpdateTime = DateTime.UtcNow
    };
}
