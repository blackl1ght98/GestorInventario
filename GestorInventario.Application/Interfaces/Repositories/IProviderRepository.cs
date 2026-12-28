using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IProviderRepository
    {
        //Consultas
        IQueryable<Proveedores> ObtenerProveedores();
        Task<Proveedores> ObtenerProveedorIdAsync(int id);
        Task<Proveedores> ObtenerProveedoresConProductosAsync(int Id);
        Task<Proveedores> ObtenerProveedorNombreAsync(string nombreProveedor);
        //Operaciones
 
    
        Task<OperationResult<Proveedores>> AddAsync(Proveedores proveedore);
        Task<OperationResult<Proveedores>> UpdateAsync(Proveedores proveedore);
        Task<OperationResult<Proveedores>> DeleteAsync(Proveedores proveedore);


    }
}
