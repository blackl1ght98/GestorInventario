namespace GestorInventario.Application.DTOS.Products;

public class CrearProductoDto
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