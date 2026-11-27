using GestorInventario.Application.DTOS.Auth;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Interfaces;

public interface ISigningCredentialsProvider
{
    Task<SigningCredentials> GetCredentialsAsync(
        TokenUserClaimsDto usuario,
        string? cacheKeySuffix = null,
        TimeSpan? cacheTtl = null);
}