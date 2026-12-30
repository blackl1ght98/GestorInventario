using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Middlewares;

/// <summary>
/// Valida el token antiforgery en TODOS los métodos unsafe (POST/PUT/PATCH/
/// DELETE) a nivel de middleware: cierra el hueco de los endpoints que no
/// llevan [ValidateAntiForgeryToken] (22 identificados en la auditoría) y
/// protege los futuros por defecto.
///
/// Las vistas ya renderizan el token (@Html.AntiForgeryToken() + form tag
/// helper) y el JS lo envía en la cabecera RequestVerificationToken
/// (meta[name=csrf-token] de _Head.cshtml). En fallo responde 400 sin
/// ejecutar la acción.
///
/// Exenciones puntuales: si algún endpoint legítimo no puede llevar token, se
/// marca con [IgnoreAntiforgeryToken] y este middleware lo honra (metadata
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

    public AntiforgeryGuardMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (MetodosUnsafe.Contains(context.Request.Method))
        {
            var ignorado = context.GetEndpoint()?.Metadata
                .GetMetadata<IgnoreAntiforgeryTokenAttribute>() is not null;

            if (!ignorado)
            {
                try
                {
                    var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                    await antiforgery.ValidateRequestAsync(context);
                }
                catch (AntiforgeryValidationException)
                {
                    // Token ausente o inválido: 400 y la acción NO se ejecuta.
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
            }
        }

        await _next(context);
    }
}
