using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static  class ProductoMapper
{
    public static Productos CrearProducto(DatosProductoDto dto)
    {
        return new Productos
        {
            NombreProducto = dto.NombreProducto,
            Descripcion = dto.DescripcionProducto,
            Imagen = dto.Imagen,
            Cantidad = dto.Cantidad,
            Precio = dto.Precio,
            FechaCreacion = dto.FechaCreacion,
            FechaModificacion = dto.FechaModificacion,
            IdProveedor = dto.IdProveedor,
            CodigoBarras = dto.CodigoBarras,
            TipoCodigoBarras = dto.TipoCodigoBarras,
            CodigoBarrasImagen = dto.CodigoBarrasImagen,
        };
    }

    public static void AplicarCambios(Productos producto, EditarProductoDto dto)
    {
        producto.NombreProducto = dto.NombreProducto;
        producto.Descripcion = dto.Descripcion;
        producto.Cantidad = dto.Cantidad;
        producto.Precio = dto.Precio;
        producto.IdProveedor = dto.IdProveedor;
        producto.FechaModificacion = DateTime.UtcNow;
    }
}