namespace GestorInventario.ViewModels.Products;

public class ProductoViewmodel
{
    public string Imagen { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string NombreProveedor { get; set; } = null!;
    public string Descripcion { get; set; } = null!;
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public int Id { get; set; }
}