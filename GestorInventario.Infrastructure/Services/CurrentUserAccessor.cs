using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.enums.Usuario;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace GestorInventario.Infrastructure.Services
{
    public class CurrentUserAccessor : ICurrentUserAccessor
    {
        private readonly IHttpContextAccessor _contextAccessor;

        public CurrentUserAccessor(IHttpContextAccessor contextAccessor)
        {
            _contextAccessor = contextAccessor;
        }

        public int GetCurrentUserId()
        {
            var principal = _contextAccessor.HttpContext?.User;

            if (principal == null || !principal.Identity!.IsAuthenticated)
            {
                LimpiarCookiesCompletamente();
                return 0;
            }

            var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(value) || !int.TryParse(value, out var id))
            {
                LimpiarCookiesCompletamente();
                return 0;
            }

            return id;
        }
        private void LimpiarCookiesCompletamente()
        {
            var httpContext = _contextAccessor.HttpContext;
            if (httpContext == null) return;

            // Borrar las cookies de la peticion, EXCEPTO las antiforgery:
            // romper a mitad de peticion el par cookie+token invalidaba cualquier
            // token ya renderizado en la pagina (login 400 en paginas anonimas
            // que leian la identidad). La limpieza es solo de cookies de auth.
            foreach (var cookie in httpContext.Request.Cookies)
            {
                if (cookie.Key.StartsWith(".AspNetCore.Antiforgery.", StringComparison.OrdinalIgnoreCase))
                    continue;
                httpContext.Response.Cookies.Delete(cookie.Key);
            }

            // Borrar específicamente las cookies de autenticación.
            // (Eliminado el borrado de ".AspNetCore.Antiforgery.VVHw_PaTSjY":
            // sufijo hardcodeado de una instancia antigua que ya no existe; el
            // bucle de arriba ya borra toda cookie presente en la petición.)
            httpContext.Response.Cookies.Delete("auth");         
            httpContext.Response.Cookies.Delete("refreshToken");
            httpContext.Response.Cookies.Delete(CookieAuthenticationDefaults.CookiePrefix + "Application");
        }
        public string? GetCurrentUserEmail()
        {
            return _contextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);
        }

       
        public bool IsAdmin()
        {
            return _contextAccessor.HttpContext?.User?.IsInRole(Rol.Administrador.ToString()) ?? false;
        }

        public bool IsAdminOrUser()
        {
            var user = _contextAccessor.HttpContext?.User;

            if (user == null)
            {
                return false;
            }

            return user.IsInRole(Rol.Administrador.ToString()) || 
                   user.IsInRole(Rol.Usuario.ToString());
        }
        public ClaimsPrincipal? GetPrincipal() => _contextAccessor.HttpContext?.User;
        public string GetClientIpAddress()
        {
            var httpContext = _contextAccessor.HttpContext;
            if (httpContext == null)
            {
                return string.Empty;
            }

            var ip = httpContext.Connection.RemoteIpAddress;
            if (ip == null)
            {
                return string.Empty;
            }

            
            if (ip.Equals(IPAddress.IPv6Loopback))
                return IPAddress.Loopback.ToString();

          
            if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.IsIPv4MappedToIPv6)
                return ip.MapToIPv4().ToString();

            return ip.ToString();
        }

        public string? GetClientUserAgent()
        {
            var userAgent = _contextAccessor.HttpContext?.Request?.Headers["User-Agent"].FirstOrDefault();
            return string.IsNullOrEmpty(userAgent) ? null : userAgent;
        }
        public string GetRequestMethod()
        {
            return _contextAccessor.HttpContext?.Request?.Method ?? "Unknown";
        }
        public bool IsAuthenticated()
        {
            return _contextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;
        }
    }
}
