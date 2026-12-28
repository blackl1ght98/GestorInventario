using Microsoft.AspNetCore.Http;

namespace GestorInventario.Infrastructure.Interfaces.Middleware;

/// <summary>
/// Procesa la autenticación de cada petición: valida el access token y, si no
/// es válido, intenta renovarlo con el refresh token.
/// </summary>
public interface IAuthenticationProcessor
{
    Task ProcessAsync(HttpContext context, Func<Task> next);
}
