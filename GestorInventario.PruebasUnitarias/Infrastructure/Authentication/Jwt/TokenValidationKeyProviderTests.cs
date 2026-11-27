using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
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
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access);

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
                .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access));

        Assert.Equal("La clave JWT es requerida.", ex.Message);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricFixed_DevuelveClavePublicaRsa()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricFixed"));
        using var rsa = RSA.Create(2048);
        _settingsMock.Setup(s => s.ObtenerPublicKeyFixed()).Returns(rsa);

        var key = await CrearSut("AsymmetricFixed")
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access);

        var rsaKey = Assert.IsType<RsaSecurityKey>(key);
        Assert.Equal(rsa.ExportParameters(false).Modulus, rsaKey.Parameters.Modulus);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamic_LeeClaveDelCacheConKidYProposito()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        using var rsa = RSA.Create(2048);
        var publicKey = JsonConvert.SerializeObject(rsa.ExportParameters(false));
        _cacheMock.Setup(c => c.GetStringAsync("42PublicKey")).ReturnsAsync(publicKey);

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access);

        var rsaKey = Assert.IsType<RsaSecurityKey>(key);
        Assert.Equal("42", rsaKey.KeyId);
        Assert.Equal(rsa.ExportParameters(false).Modulus, rsaKey.Parameters.Modulus);
        _cacheMock.Verify(c => c.GetStringAsync("42PublicKey"), Times.Once);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicRefresh_LeeClaveDeRefresh()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        using var rsa = RSA.Create(2048);
        _cacheMock.Setup(c => c.GetStringAsync("42PublicKeyRefresco"))
            .ReturnsAsync(JsonConvert.SerializeObject(rsa.ExportParameters(false)));

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Refresh);

        Assert.NotNull(key);
        _cacheMock.Verify(c => c.GetStringAsync("42PublicKeyRefresco"), Times.Once);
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

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicSinClaveEnCache_DevuelveNull()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _cacheMock.Setup(c => c.GetStringAsync(It.IsAny<string>()))
            .ReturnsAsync((string?)null);

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access);

        Assert.Null(key);
    }

    [Fact]
    public async Task GetKeyAsync_AsymmetricDynamicJsonInvalido_DevuelveNull()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _cacheMock.Setup(c => c.GetStringAsync(It.IsAny<string>())).ReturnsAsync("no-es-json");

        var key = await CrearSut("AsymmetricDynamic")
            .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access);

        Assert.Null(key);
    }

    [Fact]
    public async Task GetKeyAsync_ModoNoSoportado_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "ModoRaro"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("ModoRaro")
                .GetKeyAsync(TokenConKid("42"), TokenPurpose.Access));

        Assert.Contains("Modo de autenticación no soportado", ex.Message);
    }
}
