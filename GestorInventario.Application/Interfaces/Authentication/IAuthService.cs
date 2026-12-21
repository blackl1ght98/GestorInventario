using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface IAuthService
    {
        Task<OperationResult<(int usuarioId, string email)>> Login(LoginDto model);
        Task<OperationResult<string>> SetNewPasswordAsync(SetNewPasswordDto cambio);
        Task<OperationResult<string>> ChangePassword(string passwordAnterior, string passwordActual);
        Task<OperationResult<RestorePasswordDto>> PrepareRestorePassModel(int userId, string token);
        Task<OperationResult<string>> EnviarCorreoResetAsync(string email);
        Task<OperationResult<int>> CompletarMfaAsync(string userId, string codigo);
       
    }
}
