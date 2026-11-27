using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.DTOS.User;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface ITokenStrategy
    {
        Task<LoginResponseDto> GenerateTokenAsync(TokenUserClaimsDto credencialesUsuario);
    }
}
