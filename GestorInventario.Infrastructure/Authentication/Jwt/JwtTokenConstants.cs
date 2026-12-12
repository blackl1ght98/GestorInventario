namespace GestorInventario.Infrastructure.Authentication.Jwt;

public static class JwtTokenConstants
{
    /// <summary>Claim que distingue access de refresh en todos los modos de firma.</summary>
    public const string PurposeClaim = "token_use";
    public const string AccessPurpose = "access";
    public const string RefreshPurpose = "refresh";

    /// <summary>Margen único de validación, caché y TTL del jti.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    /// <summary>Prefijo común de todas las claves JWT en caché.</summary>
    public const string CacheKeyPrefix = "jwt:";

    /// <summary>Sufijos de las claves públicas usadas para validar los tokens.</summary>
    public const string AccessPublicKeySuffix = "PublicKey";
    public const string RefreshPublicKeySuffix = "PublicKeyRefresco";

    /// <summary>Márgenes de renovación de esas claves públicas en caché.</summary>
    public static readonly TimeSpan AccessKeyRenewalGrace = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan RefreshKeyRenewalGrace = TimeSpan.FromHours(6);

    /// <summary>Prefijos de las claves de caché de los refresh tokens.</summary>
    public const string RefreshTokenKeyPrefix = $"{CacheKeyPrefix}refresh:";
    public const string RefreshIndexKeyPrefix = $"{CacheKeyPrefix}refresh:index:";
    public const string RefreshRotationKeyPrefix = $"{CacheKeyPrefix}refresh:rotated:";

    /// <summary>
    /// Ventana en la que un segundo consumo del mismo jti se considera renovación
    /// concurrente (otra petición ya rotó la cookie) y no reuso malicioso.
    /// </summary>
    public static readonly TimeSpan RefreshRotationWindow = TimeSpan.FromSeconds(60);
}
