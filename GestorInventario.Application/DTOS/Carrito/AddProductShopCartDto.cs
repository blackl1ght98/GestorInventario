namespace GestorInventario.Application.DTOS.Carrito;

public class AddProductShopCartDto
{
    public int IdProducto { get; set; }
    public int Cantidad { get; set; }
    public int UsuarioId { get; set; }
}