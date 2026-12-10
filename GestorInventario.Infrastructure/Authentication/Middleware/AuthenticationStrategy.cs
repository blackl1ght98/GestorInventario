using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Interfaces;
using GestorInventario.Infrastructure.Interfaces.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.Middleware;

public class AuthenticationStrategy : IAuthenticationMiddlewareStrategy
{
    private readonly ITokenValidationKeyProvider _keyProvider;
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly IJwtTokenSettings _jwtTokenSettings;
    private readonly ILogger<AuthenticationStrategy> _logger;

    public AuthenticationStrategy(
        ITokenValidationKeyProvider keyProvider,
        IUserRepository userRepository,
        IJwtTokenGenerator tokenGenerator,
        IJwtTokenSettings jwtTokenSettings,
        ILogger<AuthenticationStrategy> logger)
    {
        _keyProvider = keyProvider;
        _userRepository = userRepository;
        _tokenGenerator = tokenGenerator;
        _jwtTokenSettings = jwtTokenSettings;
        _logger = logger;
    }
//
    public async Task ProcessAuthentication(HttpContext context, Func<Task> next)
    {
        try
        {
            var token = context.Request.Cookies["auth"];
            var refreshToken = context.Request.Cookies["refreshToken"];

            if (!string.IsNullOrEmpty(token))
            {
                var principal = await ValidateAsync(token, TokenPurpose.Access);
                if (principal != null)
                {
                    context.User = principal;
                }
                else if (!string.IsNullOrEmpty(refreshToken))
                {
                    await HandleExpiredTokenAsync(context, refreshToken);
                }
            }
            else if (!string.IsNullOrEmpty(refreshToken))
            {
                await HandleExpiredTokenAsync(context, refreshToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en el middleware de autenticación para la ruta {Path}", context.Request.Path);
        }

        await next();
    }

    private async Task<ClaimsPrincipal?> ValidateAsync(string token, TokenPurpose purpose)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(token);
            if (jwtToken.ValidTo < DateTime.UtcNow)
            {
                _logger.LogWarning("Token expirado ({Purpose})", purpose);
                return null;
            }

            var key = await _keyProvider.GetKeyAsync(jwtToken, purpose);
            if (key is null)
            {
                _logger.LogWarning("No se pudo resolver la clave de validación ({Purpose})", purpose);
                return null;
            }

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = true,
                ValidIssuer = _jwtTokenSettings.ObtenerIssuer(),
                ValidateAudience = true,
                ValidAudience = _jwtTokenSettings.ObtenerAudience(),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(5)
            };

            return handler.ValidateToken(token, validationParameters, out _);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validando token ({Purpose})", purpose);
            return null;
        }
    }

    private async Task HandleExpiredTokenAsync(HttpContext context, string refreshToken)
    {
        var principal = await ValidateAsync(refreshToken, TokenPurpose.Refresh);
        if (principal is null)
        {
            _logger.LogError("Refresh token no válido o expirado");
            RedirectToLogin(context);
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(refreshToken);
        var userIdStr = jwtToken.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
        {
            _logger.LogError("No se encontró un userId válido en el refresh token");
            RedirectToLogin(context);
            return;
        }

        var user = await _userRepository.ObtenerUsuarioPorId(userId);
        if (user == null)
        {
            _logger.LogError("Usuario {UserId} no encontrado en base de datos", userId);
            RedirectToLogin(context);
            return;
        }

        var dto = new TokenUserClaimsDto
        {
            usuarioId = user.Id,
            nombreRol = user.IdRolNavigation.Nombre,
            userEmail = user.Email
        };

        var newAccessToken = await _tokenGenerator.GenerateAccessTokenAsync(dto);
        var newRefreshToken = await _tokenGenerator.GenerateRefreshTokenAsync(dto);

        var minutos = _jwtTokenSettings.ObtenerDuracionAccessTokenMinutos();
        var horas = _jwtTokenSettings.ObtenerDuracionRefreshTokenHoras();

        context.Response.Cookies.Append("auth", newAccessToken, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = true,
            Expires = DateTime.UtcNow.AddMinutes(minutos)
        });

        context.Response.Cookies.Append("refreshToken", newRefreshToken, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = true,
            Expires = DateTime.UtcNow.AddHours(horas)
        });

        var newPrincipal = await ValidateAsync(newAccessToken, TokenPurpose.Access);
        if (newPrincipal != null)
        {
            context.User = newPrincipal;
        }

        _logger.LogInformation("Tokens regenerados con éxito para usuario {UserId}", userId);
    }

    private void RedirectToLogin(HttpContext context)
    {
        foreach (var cookie in context.Request.Cookies)
        {
            context.Response.Cookies.Delete(cookie.Key);
        }

        if (!context.Request.Path.StartsWithSegments("/Auth/Login"))
        {
            context.Response.Redirect("/Auth/Login");
        }
    }
}
