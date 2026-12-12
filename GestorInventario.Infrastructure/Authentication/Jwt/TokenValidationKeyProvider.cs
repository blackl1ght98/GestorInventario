using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public class TokenValidationKeyProvider : ITokenValidationKeyProvider
{
    private readonly IJwtTokenSettings _jwtTokenSettings;
    private readonly IHybridCacheService _cache;
    private readonly EnvironmentConfig _environmentConfig;
    private readonly ILogger<TokenValidationKeyProvider> _logger;

    public TokenValidationKeyProvider(
        IJwtTokenSettings jwtTokenSettings,
        IHybridCacheService cache,
        IConfiguration configuration,
        ILogger<TokenValidationKeyProvider> logger)
    {
        _jwtTokenSettings = jwtTokenSettings;
        _cache = cache;
        _environmentConfig = new EnvironmentConfig(configuration);
        _logger = logger;
    }

    public Task<SecurityKey?> GetKeyAsync(JwtSecurityToken token, TokenPurpose purpose)
    {
        return _environmentConfig.AuthMode switch
        {
            "Symmetric" => Task.FromResult<SecurityKey?>(GetSymmetricKey()),
            "AsymmetricFixed" => Task.FromResult<SecurityKey?>(GetFixedKey()),
            "AsymmetricDynamic" => GetDynamicKeyAsync(token, purpose),
            _ => throw new InvalidOperationException($"Modo de autenticación no soportado: {_environmentConfig.AuthMode}.")
        };
    }

    private SecurityKey GetSymmetricKey()
    {
        var secret = _jwtTokenSettings.ObtenerClaveJWT();
        if (string.IsNullOrEmpty(secret))
            throw new InvalidOperationException("La clave JWT es requerida.");

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    private SecurityKey GetFixedKey()
    {
        var rsa = _jwtTokenSettings.ObtenerPublicKeyFixed();
        return new RsaSecurityKey(rsa.ExportParameters(false));
    }

    private async Task<SecurityKey?> GetDynamicKeyAsync(JwtSecurityToken token, TokenPurpose purpose)
    {
        var kid = token.Header.Kid;
        if (string.IsNullOrEmpty(kid))
        {
            _logger.LogWarning("Token sin 'kid' para validar {Purpose}", purpose);
            return null;
        }

        // El kid lo genera nuestro propio servicio de firmado, no el cliente:
        // en modo dinámico es un GUID por emisión. No se interpreta su contenido,
        // cualquier kid no vacío identifica una clave pública en caché.
        if (string.IsNullOrWhiteSpace(kid))
        {
            _logger.LogWarning("Kid vacío para {Purpose}", purpose);
            return null;
        }

        var publicKeyJson = await _cache.GetStringAsync(JwtCacheKeys.Build(kid, purpose));
        if (string.IsNullOrEmpty(publicKeyJson))
        {
            _logger.LogWarning("Clave pública no encontrada en caché para kid: {Kid} ({Purpose})", kid, purpose);
            return null;
        }

        try
        {
            var publicKeyParams = JsonConvert.DeserializeObject<RSAParameters>(publicKeyJson);
            return new RsaSecurityKey(publicKeyParams) { KeyId = kid };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deserializando clave pública para kid: {Kid}", kid);
            return null;
        }
    }
}
