using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace GestorInventario.Infrastructure.Configuration
{
    public static class AntiforgeryExtensions
    {
        public static IServiceCollection ConfigureAntiforgery(this IServiceCollection services)
        {
           services.AddAntiforgery(options =>
            {
                // Nombre FIJO: por defecto ASP.NET Core genera un sufijo aleatorio
                // por arranque, lo que invalida las cookies de todas las pestañas
                // abiertas en cada reinicio (400 en el siguiente POST). Con nombre
                // fijo + keys de DataProtection persistentes (local ya lo es; en
                // contenedor requiere volumen), las pestañas sobreviven reinicios.
                options.Cookie.Name = ".AspNetCore.Antiforgery.GestorInventario";
                options.Cookie.SameSite = SameSiteMode.None;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                // Explícito por intención (ya era el default del framework,
                // verificado en el Set-Cookie real): el JS de la app lee el
                // token del <meta name="csrf-token"> de _Head.cshtml, nunca
                // de la cookie — HttpOnly no rompe ningún flujo.
                options.Cookie.HttpOnly = true;
            });
            return services;
        }
    }
}
