using Microsoft.AspNetCore.Http;

namespace GestorInventario.Infrastructure.Authentication.Cookies;

/// <summary>
/// Único lugar que escribe y borra las cookies de autenticación, para que el
/// login, el MFA y la renovación usen exactamente los mismos atributos.
/// </summary>
public static class AuthCookieWriter
{
    public const string AccessCookie = "auth";
    public const string RefreshCookie = "refreshToken";
    public const string MfaCookie = "mfa_pending";

    public static void Escribir(
        HttpResponse response, string accessToken, string refreshToken, int minutos, int horas)
    {
        var opciones = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.None,
            IsEssential = true,
            Path = "/"
        };

        response.Cookies.Append(AccessCookie, accessToken,
            Copiar(opciones, DateTime.UtcNow.AddMinutes(minutos)));
        response.Cookies.Append(RefreshCookie, refreshToken,
            Copiar(opciones, DateTime.UtcNow.AddHours(horas)));
    }

    public static void Borrar(HttpResponse response)
    {
        response.Cookies.Delete(AccessCookie, OpcionesBorrado());
        response.Cookies.Delete(RefreshCookie, OpcionesBorrado());
    }

    public static void BorrarMfa(HttpResponse response) =>
        response.Cookies.Delete(MfaCookie, OpcionesBorrado());

    private static CookieOptions Copiar(CookieOptions baseOptions, DateTime? expires) => new()
    {
        HttpOnly = baseOptions.HttpOnly,
        Secure = baseOptions.Secure,
        SameSite = baseOptions.SameSite,
        IsEssential = baseOptions.IsEssential,
        Path = baseOptions.Path,
        Expires = expires
    };

    private static CookieOptions OpcionesBorrado() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.None,
        IsEssential = true,
        Path = "/"
    };
}
