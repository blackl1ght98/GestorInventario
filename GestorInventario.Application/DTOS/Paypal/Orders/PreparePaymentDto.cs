namespace GestorInventario.Application.DTOS.Paypal.Orders;

public class PreparePaymentDto
{
    public int ProductoId { get; set; }
    public int Cantidad { get; set; }
}