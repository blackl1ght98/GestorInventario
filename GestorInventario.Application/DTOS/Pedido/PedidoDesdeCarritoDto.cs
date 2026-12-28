namespace GestorInventario.Application.DTOS.Pedido;

/// <summary>
/// Datos del carrito ya calculados (subtotal, IVA, total y moneda) para
/// convertirlo en un pedido. Id es el identificador del carrito de origen.
/// </summary>
public class PedidoDesdeCarritoDto
{
    public int Id { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public string Currency { get; set; } = string.Empty;
}
