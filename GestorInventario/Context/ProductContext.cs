using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.Context;

public class ProductContext
{
    public required string OrdenarPorPrecio { get; set; }
    public int? IdProveedor { get; set; }
    public required  SelectList Proveedores { get; set; }
}