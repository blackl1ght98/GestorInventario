using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Interfaces;

public interface ISigningCredentialsProvider
{
    Task<SigningCredentials> GetCredentialsAsync(TokenUserClaimsDto usuario, TokenPurpose purpose);
}