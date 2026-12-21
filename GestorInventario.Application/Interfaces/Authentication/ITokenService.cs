using GestorInventario.Application.DTOS.Auth;

using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface ITokenService
    {
        Task<OperationResult<TokenResponseDto>> GenerarTokenAsync(int usuarioId);
    }
}
