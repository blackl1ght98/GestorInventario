using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.PruebasUnitarias.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

[Collection(EnvironmentVariablesCollection.Name)]
public class SigningCredentialsProviderTests
{
    private readonly Mock<IJwtTokenSettings> _settingsMock = new();
    private readonly Mock<IHybridCacheService> _cacheMock = new();
    private readonly Mock<ILogger<SigningCredentialsProvider>> _loggerMock = new();

    private static IConfiguration Configurar(string mode)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AuthMode"] = mode })
            .Build();

    private SigningCredentialsProvider CrearSut(string mode)
        => new(_settingsMock.Object, _cacheMock.Object, Configurar(mode), _loggerMock.Object);

    private static TokenUserClaimsDto Usuario() => new()
    {
        usuarioId = 42,
        userEmail = "user@test.com",
        nombreRol = "Administrador"
    };

    private static string ClaveValida() => "una-clave-de-al-menos-32-bytes-de-longitud!!";

    [Fact]
    public async Task GetCredentialsAsync_SymmetricSinClave_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "Symmetric"));
        _settingsMock.Setup(s => s.ObtenerClaveJWT()).Returns((string)null!);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("Symmetric").GetCredentialsAsync(Usuario(), TokenPurpose.Access));

        Assert.Equal("La clave JWT no está configurada.", ex.Message);
    }

    [Fact]
    public async Task GetCredentialsAsync_SymmetricClaveCorta_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "Symmetric"));
        _settingsMock.Setup(s => s.ObtenerClaveJWT()).Returns("clave-corta");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("Symmetric").GetCredentialsAsync(Usuario(), TokenPurpose.Access));

        Assert.Equal("La clave JWT debe tener al menos 32 bytes.", ex.Message);
    }

    [Fact]
    public async Task GetCredentialsAsync_SymmetricClaveValida_DevuelveHmacSha256()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "Symmetric"));
        _settingsMock.Setup(s => s.ObtenerClaveJWT()).Returns(ClaveValida());

        var credenciales = await CrearSut("Symmetric")
            .GetCredentialsAsync(Usuario(), TokenPurpose.Access);

        Assert.Equal(SecurityAlgorithms.HmacSha256, credenciales.Algorithm);
        var key = Assert.IsType<SymmetricSecurityKey>(credenciales.Key);
        Assert.Equal(Encoding.UTF8.GetBytes(ClaveValida()), key.Key);
        _cacheMock.Verify(c => c.SetStringAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan?>()), Times.Never);
    }

    [Fact]
    public async Task GetCredentialsAsync_AsymmetricFixedSinClavePrivada_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricFixed"));
        _settingsMock.Setup(s => s.ObtenerClavePrivada()).Returns((string)null!);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("AsymmetricFixed").GetCredentialsAsync(Usuario(), TokenPurpose.Access));

        Assert.Equal("La clave privada no está configurada.", ex.Message);
    }

    [Fact]
    public async Task GetCredentialsAsync_AsymmetricFixedConClave_DevuelveRsaSinKid()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricFixed"));
        using var rsa = RSA.Create(2048);
        _settingsMock.Setup(s => s.ObtenerClavePrivada()).Returns(rsa.ToXmlString(true));

        var credenciales = await CrearSut("AsymmetricFixed")
            .GetCredentialsAsync(Usuario(), TokenPurpose.Access);

        Assert.Equal(SecurityAlgorithms.RsaSha256, credenciales.Algorithm);
        var key = Assert.IsType<RsaSecurityKey>(credenciales.Key);
        Assert.Null(key.KeyId);
        Assert.NotNull(key.Parameters.Modulus);
    }

    [Fact]
    public async Task GetCredentialsAsync_AsymmetricDynamicAccess_CacheaClaveConTtlDelTokenMasMargen()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _settingsMock.Setup(s => s.ObtenerDuracionAccessTokenMinutos()).Returns(10);

        var credenciales = await CrearSut("AsymmetricDynamic")
            .GetCredentialsAsync(Usuario(), TokenPurpose.Access);

        var key = Assert.IsType<RsaSecurityKey>(credenciales.Key);
        Assert.True(Guid.TryParseExact(key.KeyId, "N", out _));
        _cacheMock.Verify(c => c.SetStringAsync(
            $"jwt:{key.KeyId}PublicKey",
            It.Is<string>(json => json.Contains("Modulus")),
            TimeSpan.FromMinutes(15)), Times.Once);
    }

    [Fact]
    public async Task GetCredentialsAsync_AsymmetricDynamicRefresh_CacheaClaveConTtlDelTokenMasMargen()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        _settingsMock.Setup(s => s.ObtenerDuracionRefreshTokenHoras()).Returns(24);

        var credenciales = await CrearSut("AsymmetricDynamic")
            .GetCredentialsAsync(Usuario(), TokenPurpose.Refresh);

        var key = Assert.IsType<RsaSecurityKey>(credenciales.Key);
        Assert.True(Guid.TryParseExact(key.KeyId, "N", out _));
        _cacheMock.Verify(c => c.SetStringAsync(
            $"jwt:{key.KeyId}PublicKeyRefresco",
            It.IsAny<string>(),
            TimeSpan.FromHours(30)), Times.Once);
    }

    [Fact]
    public async Task GetCredentialsAsync_ModoNoSoportado_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "ModoRaro"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CrearSut("ModoRaro").GetCredentialsAsync(Usuario(), TokenPurpose.Access));

        Assert.Contains("Modo de autenticación no soportado", ex.Message);
    }
}
