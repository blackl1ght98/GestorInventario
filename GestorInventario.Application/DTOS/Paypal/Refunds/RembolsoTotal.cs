namespace GestorInventario.Application.DTOS.Paypal.Refunds;

public class RembolsoTotal
{
    public List<int> DetallesIds { get; set; } = new();
    public decimal AmountRefunded { get; set; }
    public int PedidoId { get; set; }
}