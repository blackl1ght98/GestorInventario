namespace GestorInventario.Application.DTOS.Paypal.Refunds
{
    public class RefundItemsDto
    {
        public string ItemName { get; set; } = string.Empty;
        public int ItemQuantity { get; set; }
        public decimal ItemPrice { get; set; }
        public string ItemCurrency { get; set; } = string.Empty;
        public string ItemSku { get; set; } = string.Empty;
        public decimal PrecioUnitario { get; set; }
        public decimal SubtotalSinIva { get; set; }
        public decimal Iva { get; set; }
        public decimal TotalConIva { get; set; }
    }
}
