namespace GestorInventario.Application.DTOS.Paypal;

public class PreparePaymentDto
{
    public int ProductoId { get; set; }
    public int Cantidad { get; set; }
}