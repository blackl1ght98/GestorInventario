namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Linea de una orden de compra: que producto, cuantas unidades y a que
/// coste unitario pactado (precio de COMPRA sin IVA, distinto del
/// Productos.Precio de venta).
/// </summary>
public record LineaOrdenCompraDto
{
    public required int IdProducto { get; init; }

    public required int Cantidad { get; init; }

    public required decimal CostoUnitario { get; init; }
}
