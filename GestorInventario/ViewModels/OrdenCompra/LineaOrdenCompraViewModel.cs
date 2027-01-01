namespace GestorInventario.ViewModels.OrdenCompra;

/// <summary>
/// Linea de detalle de una orden de compra, con su avance de recepcion.
/// </summary>
public class LineaOrdenCompraViewModel
{
    public int Id { get; set; }
    public string NombreProducto { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public int CantidadRecibida { get; set; }
    public decimal CostoUnitario { get; set; }
    public decimal Subtotal { get; set; }

    // --- Calculadas (presentacion) ---

    public int Pendiente => Cantidad - CantidadRecibida;

    public int PctLinea =>
        Cantidad > 0 ? (int)Math.Round(100.0 * CantidadRecibida / Cantidad) : 0;

    public bool EstaCompleta => Pendiente == 0;
}