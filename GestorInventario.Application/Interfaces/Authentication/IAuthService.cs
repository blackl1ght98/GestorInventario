using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface IAuthService
    {
        Task<OperationResult<(int usuarioId, string email)>> Login(string email, LoginDto model);
        Task<OperationResult<string>> SetNewPasswordAsync(SetNewPasswordDto cambio);
        Task<OperationResult<string>> ChangePassword(string passwordAnterior, string passwordActual);
        Task<OperationResult<RestoresPasswordDto>> PrepareRestorePassModel(int userId, string token);
        Task<OperationResult<string>> EnviarCorreoResetAsync(string email);
        Task<OperationResult<int>> CompletarMfaAsync(string userId, string codigo);
        Task<OperationResult<string>> ReenviarConfirmacionAsync(string email);
    }
}
