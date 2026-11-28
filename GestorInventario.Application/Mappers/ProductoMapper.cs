using GestorInventario.Application.DTOS.Products;

using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static  class ProductoMapper
{
    public static Productos CrearProducto(CrearProductoDto dto)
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
}