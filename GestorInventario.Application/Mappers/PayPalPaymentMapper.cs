using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Mappers;

/// <summary>
/// Transformaciones puras de DTOs de PayPal a entidades de dominio.
/// No decide cuándo guardar: eso es responsabilidad del servicio.
/// </summary>
public static class PayPalPaymentMapper
{
    /// <summary>
    /// Aplica los datos del pagador y los montos sobre un detalle de pago
    /// existente, conservando su Id y sus colecciones ya persistidas.
    /// </summary>
    public static void AplicarCabecera(
        PayPalOrderDetailsDto detalles, PayPalPaymentDetails detallePago)
    {
        detallePago.PayerEmail = detalles.PayerEmail;
        detallePago.PayerFirstName = detalles.PayerFirstName;
        detallePago.PayerLastName = detalles.PayerLastName;
        detallePago.PayerId = detalles.PayerId;
        detallePago.Intent = detalles.Intent;
        detallePago.OrderStatus = detalles.Status;
        detallePago.Description = detalles.Description;
        detallePago.PayeeMerchantId = detalles.PayeeMerchantId;
        detallePago.PayeeEmail = detalles.PayeeEmail;
        detallePago.AmountTax = detalles.AmountTaxTotal;

        detallePago.AmountTotal = detalles.AmountTotal;
        detallePago.AmountCurrency = detalles.AmountCurrency;
        detallePago.AmountItemTotal = detalles.AmountItemTotal;
        detallePago.AmountShipping = detalles.AmountShipping;
    }

    public static PayPalPaymentShipping? ToShipping(
        PayPalShippingDto? shipping, PayPalPaymentDetails detallePago)
    {
        if (shipping == null)
            return null;

        var payerName = $"{detallePago.PayerFirstName} {detallePago.PayerLastName}".Trim();

        return new PayPalPaymentShipping
        {
            PaymentId = detallePago.Id,
            RecipientName = shipping.RecipientName ?? payerName,
            AddressLine1 = shipping.AddressLine1,
            City = shipping.City,
            State = shipping.State,
            PostalCode = shipping.PostalCode,
            CountryCode = shipping.CountryCode
        };
    }

    public static PayPalPaymentCaptures ToCapture(
        PayPalCaptureDto capture, string paymentId, int pedidoId) => new()
    {
        PaymentId = paymentId,
        CaptureId = capture.CaptureId,
        StatusCapture = capture.Status,
        Amount = capture.Amount,
        Currency = capture.Currency,
        FinalCapture = capture.FinalCapture,
        ProtectionEligibility = capture.ProtectionEligibility,
        TransactionFeeAmount = capture.TransactionFeeAmount,
        TransactionFeeCurrency = capture.TransactionFeeCurrency,
        ReceivableAmount = capture.ReceivableAmount,
        ReceivableCurrency = capture.ReceivableCurrency,
        ExchangeRate = capture.ExchangeRate.ToDecimalSafe(),
        DisputeCategories = capture.DisputeCategoriesJson,
        CreateTime = capture.CreateTime.ToDateTimeSafe(),
        UpdateTime = capture.UpdateTime.ToDateTimeSafe(),
        PedidoId = pedidoId
    };

    public static PayPalPaymentRefunds ToRefund(
        PayPalRefundDto refund, string paymentId, int pedidoId) => new()
    {
        PaymentId = paymentId,
        RefundId = refund.RefundId,
        Status = refund.Status,
        Amount = refund.Amount,
        Currency = refund.Currency,
        NoteToPayer = refund.NoteToPayer,
        CreateTime = refund.CreateTime.ToDateTimeSafe(),
        UpdateTime = refund.UpdateTime.ToDateTimeSafe(),
        NetAmount = refund.NetAmount,
        PaypalFee =  refund.PaypalFee,
        TotalRefundedAmount = refund.NetAmount + refund.PaypalFee,
        PedidoId = pedidoId
    };

    public static PayPalPaymentItems ToItem(PayPalItemDto item, string paymentId) => new()
    {
        PayPalId = paymentId,
        ItemName = item.Name,
        ItemSku = item.Sku,
        ItemPrice = item.UnitAmount,
        ItemCurrency = item.Currency,
        ItemTax = item.Tax,
        ItemQuantity = item.Quantity
    };
}
