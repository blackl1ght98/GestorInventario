namespace GestorInventario.Application.DTOS.Producto;

/// <summary>
/// Datos ya completos del producto (código de barras, fechas e imagen resuelta)
/// que ProductoMapper usa para construir la entidad. No es la entrada de la API web.
/// </summary>
public class DatosProductoDto
{
    public string NombreProducto { get; set; } = null!;
    public string DescripcionProducto { get; set; } = null!;
    public string Imagen { get; set; } = null!;
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaModificacion { get; set; }
    public int IdProveedor { get; set; }
    public string CodigoBarras { get; set; } = null!;
    public string  TipoCodigoBarras { get; set; } = null!;
    public string CodigoBarrasImagen { get; set; } = null!;
}