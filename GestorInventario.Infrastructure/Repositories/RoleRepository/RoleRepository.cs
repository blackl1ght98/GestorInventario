using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.RoleRepository
{
    public class RoleRepository: IRoleRepository
    {
       
        private readonly GestorInventarioContext _context;
        
       
        public RoleRepository(GestorInventarioContext context)
        {
         
            _context = context;
            
        }
        public async Task<List<Roles>> GetAllAsync() => await _context.Roles.ToListAsync();
        public string? ObtenerNombreRolPorId(int idRol) =>
            _context.Roles
                .Where(r => r.Id == idRol)
                .Select(r => r.Nombre)
                .FirstOrDefault();
        public  IQueryable<Roles> ObtenerRoles()
        {
            var roles = _context.Roles.Include(x => x.Usuarios).AsQueryable();
            return roles;
        }
        public async Task<Roles?> GetRolByNameAsync(string nombre)
            => await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == nombre);

        public async Task<OperationResult<Roles>> AddAsync(Roles rol) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(rol), rol);
        
      
       
    }
}
