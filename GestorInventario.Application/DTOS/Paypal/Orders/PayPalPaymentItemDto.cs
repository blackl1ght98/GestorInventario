namespace GestorInventario.Application.DTOS.Paypal.Orders
{
    public record PayPalPaymentItemDto
    {
        public string ItemName { get; init; } = string.Empty;
        public string ItemSku { get; init; } = string.Empty;
        public decimal? ItemPrice { get; init; }
        public string ItemCurrency { get; init; } = string.Empty;
        public decimal? ItemTax { get; init; }
        public decimal? ItemQuantity { get; init; }
    }
}