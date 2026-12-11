using GestorInventario.Domain.enums.Auth;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public static class JwtCacheKeys
{
    private const string KeyPrefix = "jwt:";
    private const string AccessSuffix = "PublicKey";
    private const string RefreshSuffix = "PublicKeyRefresco";

  
    private static readonly TimeSpan AccessRenewalGrace = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RefreshRenewalGrace = TimeSpan.FromHours(6);

    /// <summary>
    /// Construye la clave de caché a partir del 'kid' del token. El prefijo evita
    /// colisiones con otras entradas compartidas del mismo Redis.
    /// </summary>
    public static string Build(string kid, TokenPurpose purpose) => purpose switch
    {
        TokenPurpose.Access => $"{KeyPrefix}{kid}{AccessSuffix}",
        TokenPurpose.Refresh => $"{KeyPrefix}{kid}{RefreshSuffix}",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
    };

    public static TimeSpan TtlFor(TokenPurpose purpose, int accessTokenMinutes, int refreshTokenHours) =>
        purpose switch
        {
            TokenPurpose.Access => TimeSpan.FromMinutes(accessTokenMinutes) + AccessRenewalGrace,
            TokenPurpose.Refresh => TimeSpan.FromHours(refreshTokenHours) + RefreshRenewalGrace,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
        };
}
