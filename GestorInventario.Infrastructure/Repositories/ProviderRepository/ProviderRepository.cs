using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.ProviderRepository
{
    public class ProviderRepository : IProviderRepository
    {
        private readonly GestorInventarioContext _context;
       
     
        public ProviderRepository(GestorInventarioContext context)
        {
            _context = context;
           
           
        }

        public IQueryable<Proveedores> ObtenerProveedores() =>
            _context.Proveedores.ConUsuario(incluirUsuario: true);

        private IQueryable<Proveedores> ProveedoresPorId(int id) =>
            _context.Proveedores.Where(m => m.Id == id);

        public async Task<Proveedores> ObtenerProveedorId(int id) =>
            await ProveedoresPorId(id).FirstOrDefaultAsync();

        public async Task<Proveedores> ObtenerProveedorNombre(string nombreProveedor) =>
            await _context.Proveedores.FirstOrDefaultAsync(m => m.NombreProveedor == nombreProveedor);

        public async Task<Proveedores> ObtenerProveedoresConProductos(int Id) =>
            await ProveedoresPorId(Id).Include(p => p.Productos).FirstOrDefaultAsync();

        public async Task<OperationResult<Proveedores>> AddAsync(Proveedores proveedore) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(proveedore), proveedore);
       
        public async Task<OperationResult<Proveedores>> UpdateAsync(Proveedores proveedore) =>
            await _context.ExecuteWriteAsync(() => _context.UpdateEntityAsync(proveedore), proveedore);

        public async Task<OperationResult<Proveedores>> DeleteAsync(Proveedores proveedore) =>
            await _context.ExecuteWriteAsync(() => _context.DeleteEntityAsync(proveedore), proveedore);
      
    
    }

}

