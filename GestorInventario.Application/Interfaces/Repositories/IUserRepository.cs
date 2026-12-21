using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IUserRepository
    {
        //Consulta
        IQueryable<Usuarios> ObtenerUsuarios();
        IQueryable<Usuarios> ObtenerUsuariosPorRol(int rolId);
        Task<Usuarios> ObtenerUsuarioConDependenciasAsync(int id);
        Task<List<string>> ObtenerEmailsAdministradoresAsync(CancellationToken stoppingToken = default);
        Task<Usuarios?> ObtenerUsuarioPorIdAsync(int id);
        Task<Usuarios?> ObtenerEmailAsync(string email);
        Task<bool> AnyAsync();
        Task<bool> ExisteEmailAsync(string email);
        Task<List<Usuarios>> ObtenerUsuariosAsync();
        Task<Usuarios?> ObtenerPorEmailConRolAsync(string email);

        Task<Usuarios> ObtenerUsuarioConProveedoresAsync(int id);
        //Operaciones
        Task<OperationResult<string>> ActualizarUsuarioAsync(Usuarios usuario);
        Task<OperationResult<string>> ReasignarProveedoresAsync(int usuarioOrigenId, int usuarioDestinoId);
        Task<OperationResult<Usuarios>> EliminarUsuarioAsync(Usuarios usuario);
        Task<OperationResult<Usuarios>> AgregarUsuarioAsync(Usuarios usuario);

    }
}
