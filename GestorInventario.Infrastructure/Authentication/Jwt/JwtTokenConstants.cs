namespace GestorInventario.Infrastructure.Authentication.Jwt;

public static class JwtTokenConstants
{
    /// <summary>Claim que distingue access de refresh en todos los modos de firma.</summary>
    public const string PurposeClaim = "token_use";
    public const string AccessPurpose = "access";
    public const string RefreshPurpose = "refresh";

    /// <summary>Margen único de validación, caché y TTL del jti.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);
}
