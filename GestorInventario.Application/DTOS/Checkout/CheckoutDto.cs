

namespace GestorInventario.Application.DTOS.Checkout
{
    public class CheckoutDto
    {       
        public required List<CheckoutItemDto> Items { get; set; }
        public required decimal TotalAmount { get; set; }      
        public required string ReturnUrl { get; set; }
        public required string CancelUrl { get; set; }
        public required string Currency { get; set; }
        public required string NombreCompleto { get; set; }
        public required string Telefono { get; set; }
        public  string CodigoPostal { get; set; } = null!;
        public required string  Ciudad { get; set; }
        public required string Line1 { get; set; }
        public required string Line2 { get; set; }
        public decimal Subtotal {  get; set; }
        public decimal Iva {  get; set; }
    }
}
