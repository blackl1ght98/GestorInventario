using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface IAuthService
    {
        Task<OperationResult<(int usuarioId, string email)>> LoginAsync(LoginDto model);
        Task<OperationResult<string>> SetNewPasswordAsync(SetNewPasswordDto cambio);
        Task<OperationResult<string>> ChangePasswordAsync(string passwordAnterior, string passwordActual);
        Task<OperationResult<RestorePasswordDto>> PrepareRestorePassModelAsync(int userId, string token);
        Task<OperationResult<string>> EnviarCorreoResetAsync(string email);
        Task<OperationResult<int>> CompletarMfaAsync(string userId, string codigo);
       
    }
}
