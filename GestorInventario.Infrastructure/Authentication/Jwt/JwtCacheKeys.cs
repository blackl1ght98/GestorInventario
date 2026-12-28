using GestorInventario.Domain.enums.Auth;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public static class JwtCacheKeys
{
    /// <summary>
    /// Construye la clave de caché a partir del 'kid' del token. El prefijo evita
    /// colisiones con otras entradas compartidas del mismo Redis.
    /// </summary>
    public static string Build(string kid, TokenPurpose purpose) => purpose switch
    {
        TokenPurpose.Access =>
            $"{JwtTokenConstants.CacheKeyPrefix}{kid}{JwtTokenConstants.AccessPublicKeySuffix}",
        TokenPurpose.Refresh =>
            $"{JwtTokenConstants.CacheKeyPrefix}{kid}{JwtTokenConstants.RefreshPublicKeySuffix}",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
    };

    public static TimeSpan TtlFor(TokenPurpose purpose, int accessTokenMinutes, int refreshTokenHours) =>
        purpose switch
        {
            TokenPurpose.Access =>
                TimeSpan.FromMinutes(accessTokenMinutes) + JwtTokenConstants.AccessKeyRenewalGrace,
            TokenPurpose.Refresh =>
                TimeSpan.FromHours(refreshTokenHours) + JwtTokenConstants.RefreshKeyRenewalGrace,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
        };
}
