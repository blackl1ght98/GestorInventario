using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface ILoginService
    {
        Task<OperationResult<AuthResultDto>> AuthenticateAsync(LoginDto credencialesUsuario);
    }
}
