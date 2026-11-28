using GestorInventario.Application.DTOS.Supplier;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class ProviderMapper
{
    public static Proveedores CrearProveedor(CrearProveedorDto model)
    {
        return new Proveedores
        {
            NombreProveedor = model.NombreProveedor,
            Contacto = model.Contacto,
            Direccion = model.Direccion,
            IdUsuario = model.IdUsuario
        };
    }
    /// <summary>
    /// Aplica los cambios del DTO sobre una entidad ya existente para no perder su Id
    /// ni crear un registro nuevo al editar.
    /// </summary>
    public static void EditarProveedor(Proveedores proveedor, EditarProveedorDto model)
    {
        proveedor.NombreProveedor = model.NombreProveedor;
        proveedor.Contacto = model.Contacto;
        proveedor.Direccion = model.Direccion;
        proveedor.IdUsuario = model.IdUsuario;
    }
}