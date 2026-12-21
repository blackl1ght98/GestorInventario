namespace GestorInventario.Application.DTOS.Producto;

/// <summary>
/// Datos ya completos del producto (código de barras, fechas e imagen resuelta)
/// que ProductoMapper usa para construir la entidad. No es la entrada de la API web.
/// </summary>
public class DatosProductoDto
{
    public string NombreProducto { get; set; }
    public string DescripcionProducto { get; set; }
    public string Imagen { get; set; }
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaModificacion { get; set; }
    public int IdProveedor { get; set; }
    public string CodigoBarras { get; set; }
    public string  TipoCodigoBarras { get; set; }
    public string CodigoBarrasImagen { get; set; }
}