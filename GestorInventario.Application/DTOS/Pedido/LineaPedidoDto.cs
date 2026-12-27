namespace GestorInventario.Application.DTOS.Pedido;

/// <summary>
/// Línea individual de un pedido (producto, cantidad e importes).
/// </summary>
public class LineaPedidoDto
{
    public int DetalleId { get; set; }
    public string NombreProducto { get; set; } = null!;
    public string? Descripcion { get; set; }
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal SubtotalSinIva { get; set; }
    public decimal Iva { get; set; }
    public decimal Total { get; set; }
    public bool Rembolsado { get; set; }
}
