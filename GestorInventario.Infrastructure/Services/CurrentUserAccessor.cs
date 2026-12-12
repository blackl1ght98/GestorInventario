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

            if (principal == null || !principal.Identity.IsAuthenticated)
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

            // Borrar todas las cookies
            foreach (var cookie in httpContext.Request.Cookies)
            {
                httpContext.Response.Cookies.Delete(cookie.Key);
            }

            // Borrar específicamente la cookie de autenticación
            httpContext.Response.Cookies.Delete(".AspNetCore.Antiforgery.VVHw_PaTSjY");          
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

            // ::1 es el loopback IPv6 (lo que usa localhost). Las claves de
            // rate limiting se manejan en IPv4, así que lo normalizamos a 127.0.0.1.
            if (ip.Equals(IPAddress.IPv6Loopback))
                return IPAddress.Loopback.ToString();

            // MapToIPv4() solo es válido para IPv4 embebido en IPv6
            // (::ffff:192.168.1.10). Aplicarlo a un IPv6 real fabrica una IPv4
            // coleando los últimos 32 bits (de ahí salía el 0.0.0.1).
            if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.IsIPv4MappedToIPv6)
                return ip.MapToIPv4().ToString();

            return ip.ToString();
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
