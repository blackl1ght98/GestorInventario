using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public class SigningCredentialsProvider : ISigningCredentialsProvider
    {
        private readonly IJwtTokenSettings _jwtTokenSettings;
        private readonly IHybridCacheService _cache;
        private readonly EnvironmentConfig _environmentConfig;
        private readonly ILogger<SigningCredentialsProvider> _logger;

        public SigningCredentialsProvider(
            IJwtTokenSettings jwtTokenSettings,
            IHybridCacheService cache,
            IConfiguration configuration,
            ILogger<SigningCredentialsProvider> logger)
        {
            _jwtTokenSettings = jwtTokenSettings;
            _cache = cache;
            _environmentConfig = new EnvironmentConfig(configuration);
            _logger = logger;
        }

        public Task<SigningCredentials> GetCredentialsAsync(TokenUserClaimsDto usuario, TokenPurpose purpose)
        {
            return _environmentConfig.AuthMode switch
            {
                "Symmetric" => Task.FromResult(GetSymmetricCredentials()),
                "AsymmetricFixed" => Task.FromResult(GetAsymmetricFixedCredentials()),
                "AsymmetricDynamic" => GetAsymmetricDynamicCredentialsAsync(usuario, purpose),
                _ => throw new InvalidOperationException($"Modo de autenticación no soportado: {_environmentConfig.AuthMode}.")
            };
        }

        private SigningCredentials GetSymmetricCredentials()
        {
            var clave = _jwtTokenSettings.ObtenerClaveJWT();

            if (string.IsNullOrEmpty(clave))
            {
                _logger.LogError("La clave JWT no está configurada.");
                throw new InvalidOperationException("La clave JWT no está configurada.");
            }

            if (Encoding.UTF8.GetByteCount(clave) < 32)
            {
                _logger.LogError("La clave JWT es demasiado corta para HMAC-SHA256.");
                throw new InvalidOperationException("La clave JWT debe tener al menos 32 bytes.");
            }

            return new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)),
                SecurityAlgorithms.HmacSha256);
        }

        private SigningCredentials GetAsymmetricFixedCredentials()
        {
            var privateKeyXml = _jwtTokenSettings.ObtenerClavePrivada();

            if (string.IsNullOrEmpty(privateKeyXml))
                throw new InvalidOperationException("La clave privada no está configurada.");

            using var rsa = RSA.Create();
            rsa.FromXmlString(privateKeyXml);

            // En modo fijo todos comparten la misma clave: un kid por usuario no
            // aporta nada y la pública (GetFixedKey) tampoco lo lleva. Sin kid en
            // ningún lado no hay desajuste entre firma y validación.
            return new SigningCredentials(
                new RsaSecurityKey(rsa.ExportParameters(true)),
                SecurityAlgorithms.RsaSha256);
        }

        private async Task<SigningCredentials> GetAsymmetricDynamicCredentialsAsync(TokenUserClaimsDto usuario, TokenPurpose purpose)
        {
            using var rsa = RSA.Create(2048);
            var privateKey = rsa.ExportParameters(true);
            var publicKey = rsa.ExportParameters(false);

            // kid determinístico basado en el usuario: la clave pública siempre
            // está en caché bajo jwt:{usuarioId}PublicKeyRefreshco, así los refresh
            // tokens válidos siempre pueden validarse.
            var kid = usuario.usuarioId.ToString();
            var cacheKey = JwtCacheKeys.Build(kid, purpose);
            var serializedPublicKey = JsonConvert.SerializeObject(publicKey);

            var cacheTtl = JwtCacheKeys.TtlFor(
                purpose,
                _jwtTokenSettings.ObtenerDuracionAccessTokenMinutos(),
                _jwtTokenSettings.ObtenerDuracionRefreshTokenHoras());

            await _cache.SetStringAsync(cacheKey, serializedPublicKey, cacheTtl);

            return new SigningCredentials(
                new RsaSecurityKey(privateKey) { KeyId = kid },
                SecurityAlgorithms.RsaSha256);
        }
    }