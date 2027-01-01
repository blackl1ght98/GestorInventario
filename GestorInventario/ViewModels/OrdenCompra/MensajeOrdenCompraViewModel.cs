namespace GestorInventario.ViewModels.OrdenCompra;

/// <summary>
/// Mensaje del hilo de una orden de compra (proveedor <-> tienda).
/// </summary>
public class MensajeOrdenCompraViewModel
{
    public string Autor { get; set; } = string.Empty;
    public bool EsProveedor { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
}