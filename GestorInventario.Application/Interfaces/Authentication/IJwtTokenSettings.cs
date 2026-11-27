using System.Security.Claims;
using System.Security.Cryptography;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.DTOS.User;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Interfaces.Authentication
{
    public interface IJwtTokenSettings
    {
        IReadOnlyList<Claim> CrearClaims(TokenUserClaimsDto usuario);
        string ObtenerIssuer();
        string ObtenerAudience();
        int ObtenerDuracionAccessTokenMinutos();
        int ObtenerDuracionRefreshTokenHoras();
        RSA ObtenerPublicKeyFixed();
        string ObtenerClaveJWT();
        string ObtenerClavePrivada();

    }
}
