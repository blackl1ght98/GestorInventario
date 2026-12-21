namespace GestorInventario.Application.DTOS.Paypal.Refunds
{
    /// <summary>
    /// Petición para ejecutar el reembolso total de un pedido.
    /// </summary>
    public class RefundTotalRequestDto
    {
        public int PedidoId { get; set; }
        public required string Currency { get; set; }
    }
}
