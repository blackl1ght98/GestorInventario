using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.PruebasUnitarias.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Newtonsoft.Json;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

[Collection(EnvironmentVariablesCollection.Name)]
public class TokenValidationKeyProviderTests
{
    private const string Kid = "0123456789abcdef0123456789abcdef";

    private readonly Mock<IJwtTokenSettings> _settingsMock = new();
    private readonly Mock<IHybridCacheService> _cacheMock = new();
    private readonly Mock<ILogger<TokenValidationKeyProvider>> _loggerMock = new();

    private static IConfiguration Configurar(string mode)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AuthMode"] = mode })
            .Build();

    private TokenValidationKeyProvider CrearSut(string mode)
        => new(_settingsMock.Object, _cacheMock.Object, Configurar(mode), _loggerMock.Object);

    private static JwtSecurityToken TokenConKid(string? kid)
    {
        var token = new JwtSecurityToken();
        if (kid is not null)
        {
            token.Header["kid"] = kid;
        }
        return token;
    }

    [Fact]
    public async Task GetKeyAsync_Symmetric_DevuelveSymmetricSecurityKey()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "Symmetric"));
        var clave = "clave-de-prueba-de-al-menos-32-bytes!!";
        _settingsMock.Setup(s => s.ObtenerClaveJWT()).Returns(clave);

        var key = await CrearSut("Symmetric")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access);

        var symmetric = Assert.IsType<SymmetricSecurityKey>(key);
        Assert.Equal(Encoding.UTF8.GetBytes(clave), symmetric.Key);
    }

    [Fact]
    public async Task GetKeyAsync_SymmetricSinClave_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "Symmetric"));
        _settingsMock.Setup(s => s.ObtenerClaveJWT()).Returns((string)null!);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("Symmetric")
                .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access));

        Assert.Equal("La clave JWT es requerida.", ex.Message);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricFixed_DevuelveClavePublicaRsa()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricFixed"));
        using var rsa = RSA.Create(2048);
        _settingsMock.Setup(s => s.ObtenerPublicKeyFixed()).Returns(rsa);

        var key = await CrearSut("AsymmetricFixed")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access);

        var rsaKey = Assert.IsType<RsaSecurityKey>(key);
        Assert.Null(rsaKey.KeyId);
        Assert.Equal(rsa.ExportParameters(false).Modulus, rsaKey.Parameters.Modulus);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamic_LeeClaveDelCacheConKidYProposito()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        using var rsa = RSA.Create(2048);
        var publicKey = JsonConvert.SerializeObject(rsa.ExportParameters(false));
        _cacheMock.Setup(c => c.GetStringAsync($"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.AccessPublicKeySuffix}")).ReturnsAsync(publicKey);

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access);

        var rsaKey = Assert.IsType<RsaSecurityKey>(key);
        Assert.Equal(Kid, rsaKey.KeyId);
        Assert.Equal(rsa.ExportParameters(false).Modulus, rsaKey.Parameters.Modulus);
        _cacheMock.Verify(c => c.GetStringAsync($"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.AccessPublicKeySuffix}"), Times.Once);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicRefresh_LeeClaveDeRefresh()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        using var rsa = RSA.Create(2048);
        _cacheMock.Setup(c => c.GetStringAsync($"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.RefreshPublicKeySuffix}"))
            .ReturnsAsync(JsonConvert.SerializeObject(rsa.ExportParameters(false)));

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Refresh);

        Assert.NotNull(key);
        _cacheMock.Verify(c => c.GetStringAsync($"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.RefreshPublicKeySuffix}"), Times.Once);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicSinKid_DevuelveNull()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(null), TokenPurpose.Access);

        Assert.Null(key);
        _cacheMock.Verify(c => c.GetStringAsync(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("kid-1")]
    [InlineData("0123456789abcdef0123456789abcdeg")]
    public async Task GetKeyAsync_AsymmetricDynamicCualquierKidValido_ConsultaCache(string kid)
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(kid), TokenPurpose.Access);

        // Cualquier kid no vacío se consulta en caché (puede devolver null si no hay clave)
        _cacheMock.Verify(c => c.GetStringAsync(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicSinClaveEnCache_DevuelveNull()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _cacheMock.Setup(c => c.GetStringAsync(It.IsAny<string>()))
            .ReturnsAsync((string?)null);

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access);

        Assert.Null(key);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicJsonInvalido_DevuelveNull()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _cacheMock.Setup(c => c.GetStringAsync(It.IsAny<string>())).ReturnsAsync("no-es-json");

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access);

        Assert.Null(key);
    }

    [Fact]
    public async Task GetKeyAsync_ModoNoSoportado_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "ModoRaro"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("ModoRaro")
                .GetKeyAsync(TokenConKid(Kid), TokenPurpose.Access));

        Assert.Contains("Modo de autenticación no soportado", ex.Message);
    }
}
