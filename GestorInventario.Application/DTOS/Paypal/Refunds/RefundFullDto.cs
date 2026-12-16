namespace GestorInventario.Application.DTOS.Paypal.Refunds
{
    public class RefundFullDto
    {
        public required int PedidoId { get; set; }
        public required string Currency { get; set; }
       
    }
}
