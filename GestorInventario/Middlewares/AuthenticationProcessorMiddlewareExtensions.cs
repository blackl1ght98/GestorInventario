namespace GestorInventario.Middlewares;

public static class AuthenticationProcessorMiddlewareExtensions
{
    public static IApplicationBuilder UseJwtAuthentication(this IApplicationBuilder app)
    {
        return app.UseMiddleware<AuthenticationProcessorMiddleware>();
    }
}
