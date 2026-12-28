namespace GestorInventario.ViewModels.Carrito;

public class CarritoViewmodel
{
    public string Imagen { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public decimal Precio { get; set; }
    public string Descripcion { get; set; } = null!;
    public string NombreProveedor { get; set; } = null!;
    public int IdDetallePedido { get; set; }
    public int Cantidad { get; set; }
    public decimal  Total { get; set; }
}