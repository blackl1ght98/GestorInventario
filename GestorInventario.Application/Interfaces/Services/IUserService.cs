using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IUserService
    {
        Task<OperationResult<string>> CrearUsuarioAsync(RegisterUserDto model);
        Task<OperationResult<string>> EditarUsuarioAsync(EditUserDto dto);
        Task<OperationResult<string>> EliminarUsuarioAsync(int id);
        Task<OperationResult<string>> ValidarRegistroAsync(ConfirmarTokenDto confirmacion);
        Task<OperationResult<string>> CambiarEstadoUsuarioAsync(int id, bool activar);
        Task<OperationResult<string>> ValidarCorreoAsync(ConfirmarTokenDto confirmacion);
    }
}
