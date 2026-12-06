using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.enums.Usuario;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
namespace GestorInventario.Infrastructure.Repositories.AdminRepository
{
    public class UserRepository : IUserRepository
    {
        private readonly GestorInventarioContext _context;       
        private readonly ILogger<UserRepository> _logger;
    
        public UserRepository(GestorInventarioContext context,   ILogger<UserRepository> logger)
        {
            _context = context;            
            _logger = logger;     
         
        }
        
        public IQueryable<Usuarios> ObtenerUsuariosPorRol(int rolId) =>
            ObtenerUsuarios().Where(u => u.IdRol == rolId);

        public async Task<List<string>> ObtenerEmailsAdministradoresAsync(CancellationToken stoppingToken = default) =>
            await EmailsAdministradoresQuery(filtrarNulos: true).ToListAsync(stoppingToken);

        private IQueryable<string> EmailsAdministradoresQuery(bool filtrarNulos)
        {
            IQueryable<Usuarios> usuarios = _context.Usuarios
                .Where(u => u.IdRolNavigation.Nombre == Rol.Administrador.ToString());
            if (filtrarNulos)
                usuarios = usuarios.Where(u => u.Email != null);
            return usuarios.Select(u => u.Email);
        }
        public IQueryable<Usuarios> ObtenerUsuarios()
        {
            return _context.Usuarios
                .Include(u => u.IdRolNavigation)
                .AsQueryable();
        }
        public async Task<OperationResult<string>> ReasignarProveedoresAsync(int usuarioOrigenId, int usuarioDestinoId)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                // Una sola UPDATE en lugar de N round-trips por cada proveedor.
                var filasAfectadas = await _context.Proveedores
                    .Where(p => p.IdUsuario == usuarioOrigenId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(p => p.IdUsuario, usuarioDestinoId));

                return OperationResult<string>.Ok(
                    $"Proveedores reasignados correctamente ({filasAfectadas} actualizados)");
            });
        }
        public async Task<Usuarios> ObtenerUsuarioConProveedoresYPedidosAsync(int id)
        {
            var usuario = await _context.Usuarios
                .Include(u => u.Pedidos)
                .Include(u => u.Proveedores)
                .FirstOrDefaultAsync(u => u.Id == id);

            return usuario;
        }
    
        public async Task<Usuarios> ObtenerUsuarioPorId(int id)
        {
            var usuario = await _context.Usuarios.AsTracking()
                .Include(x => x.IdRolNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
            return usuario;
        }  
        public async Task<Usuarios> ObtenerEmail(string email) =>
            (await ObtenerPorEmailConRolAsync(email))!;
        public async Task<bool> AnyAsync() => await _context.Usuarios.AnyAsync();
        public async Task<List<Usuarios>> ObtenerUsuariosAsync() =>
            await ObtenerUsuarios().ToListAsync();

        public async Task<List<string>> ObtenerEmailsAdministradoresAsync() =>
            await EmailsAdministradoresQuery(filtrarNulos: false).ToListAsync();
      
        public async Task<bool> ExisteEmailAsync(string email)
        {
            return await _context.Usuarios.AnyAsync(x => x.Email == email);
        }
        public async Task<Usuarios?> ObtenerPorEmailConRolAsync(string email)
        {
            return await _context.Usuarios.Include(x=>x.IdRolNavigation).FirstOrDefaultAsync(x => x.Email == email);
        }
        public async Task<OperationResult<Usuarios>> AgregarUsuarioAsync(Usuarios usuario) =>
            await _context.ExecuteWriteAsync(
                () => _context.AddEntityAsync(usuario), usuario, "Usuario guardado");

        public async Task<OperationResult<Usuarios>> EliminarUsuarioAsync(Usuarios usuario) =>
            await _context.ExecuteWriteAsync(() => _context.DeleteEntityAsync(usuario), usuario);

        public async Task<OperationResult<string>> ActualizarUsuarioAsync(Usuarios usuario)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                _context.EntityModified(usuario);
                await _context.UpdateEntityAsync(usuario);
                return OperationResult<string>.Ok("Edicion realizada con exito");
            });
        }

    }     
}

