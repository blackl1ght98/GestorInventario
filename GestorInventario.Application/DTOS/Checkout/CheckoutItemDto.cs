namespace GestorInventario.Application.DTOS.Checkout
{
    public class CheckoutItemDto
    {
        public required string Name { get; set; }
        public   string? Description { get; set; }
        public required decimal Price { get; set; }
        public required string Currency { get; set; }
        public required string Quantity { get; set; }
        public required string Sku { get; set; }
        public required decimal TaxAmount  { get; set; }
              
    }
}
