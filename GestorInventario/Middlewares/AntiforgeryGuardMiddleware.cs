using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Middlewares;

/// <summary>
/// Valida el token antiforgery a nivel de middleware en los métodos unsafe
/// (POST/PUT/PATCH/DELETE) que NO están ya protegidos por
/// [ValidateAntiForgeryToken] (los 22 huecos de la auditoría) y que no llevan
/// [IgnoreAntiforgeryToken]: cierra el hueco y protege endpoints futuros por
/// defecto.
///
/// Los endpoints CON el atributo conservan su validación original en la fase
/// de endpoint: el guard NO duplica esa validación. La doble validación
/// (guard + atributo) sobre el mismo request causó una regresión real con
/// estados de navegador preexistentes (logout roto con 400 tras el
/// endurecimiento) sin aportar seguridad adicional: si el atributo existe,
/// el endpoint ya está cubierto.
///
/// Las vistas ya renderizan el token (@Html.AntiForgeryToken() + form tag
/// helper) y el JS lo envía en la cabecera RequestVerificationToken
/// (meta[name=csrf-token] de _Head.cshtml). En fallo responde 400 con una
/// página mínima explicativa (un 400 pelado confunde al usuario).
///
/// Exenciones puntuales: [IgnoreAntiforgeryToken] también se honra (metadata
/// del endpoint, disponible tras UseRouting — registrar SIEMPRE después de
/// app.UseRouting()).
/// </summary>
public class AntiforgeryGuardMiddleware
{
    private static readonly HashSet<string> MetodosUnsafe = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<AntiforgeryGuardMiddleware> _logger;

    public AntiforgeryGuardMiddleware(RequestDelegate next, ILogger<AntiforgeryGuardMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (MetodosUnsafe.Contains(context.Request.Method))
        {
            var metadata = context.GetEndpoint()?.Metadata;
            var ignorado = metadata?.GetMetadata<IgnoreAntiforgeryTokenAttribute>() is not null;
            // Con [ValidateAntiForgeryToken] el endpoint ya se auto-protege en la
            // fase de endpoint: el guard no duplica esa validación (ver XML-doc).
            var yaProtegido = metadata?.GetMetadata<ValidateAntiForgeryTokenAttribute>() is not null;

            if (!ignorado && !yaProtegido)
            {
                try
                {
                    var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                    await antiforgery.ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException ex)
                {
                    // El motivo REAL (cookie ausente, no descifrable, token que no
                    // casa...) queda en el log: la página amable para el usuario,
                    // el diagnóstico exacto para el que mantiene la app.
                    _logger.LogWarning(
                        "Antiforgery rechazó {Method} {Path}: {Mensaje}",
                        context.Request.Method, context.Request.Path, ex.Message);

                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.WriteAsync(
                        "<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\" />" +
                        "<title>Página expirada</title></head>" +
                        "<body style=\"font-family:system-ui,sans-serif;padding:2rem;max-width:42rem;margin:auto;\">" +
                        "<h1>Página expirada</h1>" +
                        "<p>El servidor se reinició o esta página es demasiado antigua: " +
                        "el token de seguridad ya no es válido y la acción fue rechazada por protección CSRF.</p>" +
                        "<p>Recarga la página (F5) y vuelve a intentarlo.</p>" +
                        "</body></html>");
                    return;
                }
            }
        }

        await _next(context);
    }
}
