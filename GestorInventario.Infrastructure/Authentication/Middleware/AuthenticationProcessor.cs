using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.enums;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication;
using GestorInventario.Infrastructure.Authentication.Cookies;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Interfaces;
using GestorInventario.Infrastructure.Interfaces.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.Middleware;

/// <summary>
/// Valida el access token de cada petición y, si no es válido, renueva la
/// sesión con el refresh token (con consumo de un solo uso y detección de reuso).
/// </summary>
public class AuthenticationProcessor : IAuthenticationProcessor
{
    private readonly ITokenValidationKeyProvider _keyProvider;
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly IJwtTokenSettings _jwtTokenSettings;
    private readonly IRefreshTokenStore _refreshTokenStore;
    private readonly ILogger<AuthenticationProcessor> _logger;

    public AuthenticationProcessor(
        ITokenValidationKeyProvider keyProvider,
        IUserRepository userRepository,
        IJwtTokenGenerator tokenGenerator,
        IJwtTokenSettings jwtTokenSettings,
        IRefreshTokenStore refreshTokenStore,
        ILogger<AuthenticationProcessor> logger)
    {
        _keyProvider = keyProvider;
        _userRepository = userRepository;
        _tokenGenerator = tokenGenerator;
        _jwtTokenSettings = jwtTokenSettings;
        _refreshTokenStore = refreshTokenStore;
        _logger = logger;
    }

    public async Task ProcessAsync(HttpContext context, Func<Task> next)
    {
        try
        {
            var token = context.Request.Cookies["auth"];
            var refreshToken = context.Request.Cookies["refreshToken"];

            var redirigido = false;
            if (!string.IsNullOrEmpty(token))
            {
                var principal = await ValidateAsync(token, TokenPurpose.Access);
                if (principal != null)
                {
                    context.User = principal;
                }
                else if (!string.IsNullOrEmpty(refreshToken))
                {
                    redirigido = await HandleExpiredTokenAsync(context, refreshToken);
                }
            }
            else if (!string.IsNullOrEmpty(refreshToken))
            {
                redirigido = await HandleExpiredTokenAsync(context, refreshToken);
            }

            // Si ya se emitió un redirect de autenticación, no ejecutar la acción:
            // hacerlo anula el 302 en endpoints anónimos y duplica respuestas.
            if (redirigido) return;
        }
        catch (SecurityTokenException ex)
        {
            // Solo errores de validación de token (firmado, expirado, inválido) se tratan como sesión expirada.
            _logger.LogWarning(ex, "Error de token en el middleware de autenticación para la ruta {Path}", context.Request.Path);
            AuthCookieWriter.Borrar(context.Response);
            AuthCookieWriter.BorrarMfa(context.Response);
            context.Response.Redirect("/Auth/Login");
            return;
        }
        catch (Exception ex)
        {
            // Errores de infraestructura (BD caída, configuración, etc.): no se tratan como sesión expirada.
            // Se limpian las cookies de auth pero no se redirige, permitiendo que el middleware de excepciones
            // o el endpoint manejen el error adecuadamente.
            _logger.LogError(ex, "Error inesperado en el middleware de autenticación para la ruta {Path}", context.Request.Path);
            AuthCookieWriter.Borrar(context.Response);
            AuthCookieWriter.BorrarMfa(context.Response);
        }

        await next();
    }

    private async Task<ClaimsPrincipal?> ValidateAsync(string token, TokenPurpose purpose)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(token);

            // No comprobar ValidTo aquí: ValidateLifetime aplica el ClockSkew y
            // un chequeo manual lo anularía (caducaría 5 min antes de lo previsto).
            var key = await _keyProvider.GetKeyAsync(jwtToken, purpose);
            if (key is null)
            {
                _logger.LogWarning("No se pudo resolver la clave de validación ({Purpose})", purpose);
                return null;
            }

            // El algoritmo válido depende de la clave resuelta: en modo Symmetric
            // se firma con HMAC y en los modos RSA con RsaSha256. Fijarlo evita
            // confusiones de algoritmo (p. ej. aceptar 'none' o cambiar HS por RS).
            var algoritmo = key is SymmetricSecurityKey
                ? SecurityAlgorithms.HmacSha256
                : SecurityAlgorithms.RsaSha256;

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidAlgorithms = new[] { algoritmo },
                ValidateIssuer = true,
                ValidIssuer = _jwtTokenSettings.ObtenerIssuer(),
                ValidateAudience = true,
                ValidAudience = _jwtTokenSettings.ObtenerAudience(),
                ValidateLifetime = true,
                ClockSkew = JwtTokenConstants.ClockSkew
            };

            var principal = handler.ValidateToken(token, validationParameters, out _);

            // En Symmetric y AsymmetricFixed la clave es común: sin este claim un
            // refresh (24 h) se aceptaría como access (10 min).
            var esperado = purpose == TokenPurpose.Refresh
                ? JwtTokenConstants.RefreshPurpose
                : JwtTokenConstants.AccessPurpose;
            if (!string.Equals(
                    principal.FindFirst(JwtTokenConstants.PurposeClaim)?.Value,
                    esperado,
                    StringComparison.Ordinal))
            {
                _logger.LogWarning("Token con propósito incorrecto para {Purpose}", purpose);
                return null;
            }

            return principal;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validando token ({Purpose})", purpose);
            return null;
        }
    }

    private async Task<bool> HandleExpiredTokenAsync(HttpContext context, string refreshToken)
    {
        var principal = await ValidateAsync(refreshToken, TokenPurpose.Refresh);
        if (principal is null)
        {
            _logger.LogWarning("Refresh token no válido o expirado");
            RedirectToLogin(context);
            return true;
        }

        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(refreshToken);
        var userIdStr = jwtToken.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
        {
            _logger.LogWarning("No se encontró un userId válido en el refresh token");
            RedirectToLogin(context);
            return true;
        }

        var user = await _userRepository.ObtenerUsuarioPorId(userId);
        if (user is null || user.BajaUsuario || !user.ConfirmacionEmail)
        {
            _logger.LogWarning("Renovación rechazada: usuario {UserId} inexistente, dado de baja o sin confirmar", userId);
            await _refreshTokenStore.RevokeAllAsync(userId);
            RedirectToLogin(context);
            return true;
        }

        var jti = jwtToken.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;
        if (!Guid.TryParseExact(jti, "N", out _))
        {
            _logger.LogWarning("Refresh token sin jti válido para el usuario {UserId}", userId);
            await _refreshTokenStore.RevokeAllAsync(userId);
            RedirectToLogin(context);
            return true;
        }

        var consumo = await _refreshTokenStore.ConsumeAsync(userId, jti!);
        if (consumo == RefreshTokenConsumption.ConcurrentRenewal)
        {
            // Otro request ya rotó el token; sus cookies ganaron. No revocar nada
            // ni forzar login: este request simplemente continúa sin principal.
            _logger.LogDebug("Renovación concurrente para el usuario {UserId}", userId);
            return false;
        }

        if (consumo == RefreshTokenConsumption.ReusedOrExpired)
        {
            _logger.LogWarning("Reuso detectado de refresh token para el usuario {UserId}", userId);
            await _refreshTokenStore.RevokeAllAsync(userId);
            RedirectToLogin(context);
            return true;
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
        AuthCookieWriter.Escribir(context.Response, newAccessToken, newRefreshToken, minutos, horas);

        var newPrincipal = await ValidateAsync(newAccessToken, TokenPurpose.Access);
        if (newPrincipal is null)
        {
            _logger.LogWarning("No se pudo validar el access recién emitido para {UserId}", userId);
            AuthCookieWriter.Borrar(context.Response);
            RedirectToLogin(context);
            return true;
        }

        context.User = newPrincipal;
        _logger.LogInformation("Tokens regenerados con éxito para usuario {UserId}", userId);
        return false;
    }

    private void RedirectToLogin(HttpContext context)
    {
        AuthCookieWriter.Borrar(context.Response);

        if (!context.Request.Path.StartsWithSegments("/Auth/Login"))
        {
            context.Response.Redirect("/Auth/Login");
        }
    }
}
