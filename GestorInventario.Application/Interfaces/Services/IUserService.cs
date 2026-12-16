using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IUserService
    {
        Task<OperationResult<string>> CrearUsuarioAsync(RegisterUserDto model, string? rolSolicitado = null);
        Task<OperationResult<string>> EditarUsuarioAsync(EditUserDto userVm);
        Task<OperationResult<string>> EliminarUsuarioAsync(int id);
        Task<OperationResult<string>> ValidarRegistro(ConfirmRegistrationDto confirmar);
        Task<OperationResult<string>> CambiarEstadoUsuarioAsync(int id, bool activar);
        Task<OperationResult<string>> ValidarCorreo(ConfirmEmail confirmar);
    }
}
