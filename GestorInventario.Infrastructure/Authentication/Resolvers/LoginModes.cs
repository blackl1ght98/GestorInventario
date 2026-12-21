namespace GestorInventario.Infrastructure.Authentication.Resolvers;

/// <summary>
/// Valores admitidos para LOGIN_MODE / LoginMode.
/// Centralizados para que el switch del resolver y la configuración hablen el mismo idioma.
/// </summary>
public static class LoginModes
{
    public const string Standard = "StandardLogin";
    public const string Mfa = "MfaLogin";
    public const string RoleBasedMfa = "RoleBasedMfa";
}
