using System.Security.Claims;

namespace GestorInventario.Application.Interfaces.Web
{
    public interface ICurrentUserAccessor
    {
        int GetCurrentUserId();
        string? GetCurrentUserEmail();
    
        ClaimsPrincipal? GetPrincipal();
        string GetClientIpAddress();
        string? GetClientUserAgent();
        string GetRequestMethod();
        bool IsAuthenticated();
        bool IsAdmin();
        bool IsAdminOrUser();
    }
}
