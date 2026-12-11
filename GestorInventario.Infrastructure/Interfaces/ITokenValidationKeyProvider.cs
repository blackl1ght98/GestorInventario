using System.IdentityModel.Tokens.Jwt;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Interfaces;

public interface ITokenValidationKeyProvider
{
    Task<SecurityKey?> GetKeyAsync(JwtSecurityToken token, TokenPurpose purpose);
}
