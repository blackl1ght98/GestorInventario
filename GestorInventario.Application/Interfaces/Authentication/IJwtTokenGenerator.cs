using GestorInventario.Application.DTOS.Auth;

namespace GestorInventario.Application.Interfaces.Authentication;

public interface IJwtTokenGenerator
{
    Task<string> GenerateAccessTokenAsync(TokenUserClaimsDto usuario);
    Task<string> GenerateRefreshTokenAsync(TokenUserClaimsDto usuario);
}