namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Linea de lectura de una orden de compra: datos pedidos y avance de
/// recepcion (CantidadRecibida permite entregas parciales).
/// </summary>
public record LineaOrdenCompraDetalleDto
{
    public int Id { get; init; }

    public int IdProducto { get; init; }

    public string NombreProducto { get; init; } = null!;

    public int Cantidad { get; init; }

    public decimal CostoUnitario { get; init; }

    public int CantidadRecibida { get; init; }

    public decimal Subtotal { get; init; }
}
