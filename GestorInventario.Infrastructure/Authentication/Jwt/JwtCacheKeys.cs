namespace GestorInventario.Infrastructure.Authentication.Jwt;

public static class JwtCacheKeys
{
    private const string AccessSuffix = "PublicKey";
    private const string RefreshSuffix = "PublicKeyRefresco";

    public static string Build(string usuarioId, TokenPurpose purpose) => purpose switch
    {
        TokenPurpose.Access => $"{usuarioId}{AccessSuffix}",
        TokenPurpose.Refresh => $"{usuarioId}{RefreshSuffix}",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
    };

    public static string Build(int usuarioId, TokenPurpose purpose) => Build(usuarioId.ToString(), purpose);

    public static TimeSpan? TtlFor(TokenPurpose purpose) => purpose switch
    {
        TokenPurpose.Access => null,
        TokenPurpose.Refresh => TimeSpan.FromDays(30),
        _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Propósito de token no soportado.")
    };
}
