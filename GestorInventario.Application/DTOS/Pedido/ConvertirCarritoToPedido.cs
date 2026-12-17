namespace GestorInventario.Application.DTOS.Pedido;

public class ConvertirCarritoToPedido
{
    public int Id { get; set; }
    
    public decimal Subtotal { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public string Currency { get; set; }
}