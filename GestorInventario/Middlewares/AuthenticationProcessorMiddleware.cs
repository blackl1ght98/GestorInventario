using GestorInventario.Infrastructure.Interfaces.Middleware;

namespace GestorInventario.Middlewares;

/// <summary>
/// Middleware delgado: delega el procesamiento de la autenticación de la
/// petición a <see cref="IAuthenticationProcessor"/>.
/// </summary>
public class AuthenticationProcessorMiddleware
{
    private readonly RequestDelegate _next;

    public AuthenticationProcessorMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IAuthenticationProcessor processor)
    {
        await processor.ProcessAsync(context, () => _next(context));
    }
}
