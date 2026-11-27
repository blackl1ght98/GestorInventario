using System.Security.Claims;
using System.Security.Cryptography;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.PruebasUnitarias.Helpers;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication.Jwt;

[Collection(EnvironmentVariablesCollection.Name)]
public class JwtTokenSettingsTests
{
    private static IConfiguration Configurar(params (string Key, string? Value)[] valores)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Key, v => v.Value))
            .Build();
    }

    private static JwtTokenSettings CrearSut(IConfiguration? configuration = null)
        => new(configuration ?? Configurar());

    private static TokenUserClaimsDto CrearDto() => new()
    {
        userEmail = "user@test.com",
        nombreRol = "Administrador",
        usuarioId = 5
    };

    [Fact]
    public void CrearClaims_DevuelveEmailRolYNameIdentifier()
    {
        var sut = CrearSut();

        var claims = sut.CrearClaims(CrearDto());

        Assert.Equal(3, claims.Count);
        Assert.Contains(claims, c => c.Type == ClaimTypes.Email && c.Value == "user@test.com");
        Assert.Contains(claims, c => c.Type == ClaimTypes.Role && c.Value == "Administrador");
        Assert.Contains(claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == "5");
    }

    [Fact]
    public void CrearClaims_ValoresVacios_TambienGeneraClaims()
    {
        var sut = CrearSut();
        var dto = new TokenUserClaimsDto
        {
            userEmail = string.Empty,
            nombreRol = string.Empty,
            usuarioId = 0
        };

        var claims = sut.CrearClaims(dto);

        Assert.Equal(3, claims.Count);
        Assert.Contains(claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == "0");
    }

    [Fact]
    public void ObtenerIssuerYObtenerAudience_LeenConfiguracion()
    {
        using var env = new EnvironmentVariableScope(
            ("JWT_ISSUER", null), ("JWT_AUDIENCE", null));
        var sut = CrearSut(Configurar(
            ("Jwt:Issuer", "mi-issuer"),
            ("Jwt:Audience", "mi-audience")));

        Assert.Equal("mi-issuer", sut.ObtenerIssuer());
        Assert.Equal("mi-audience", sut.ObtenerAudience());
    }

    [Fact]
    public void ObtenerDuraciones_SinConfiguracion_DevuelveValoresPorDefecto()
    {
        using var env = new EnvironmentVariableScope(
            ("ACCESS_TOKEN_MINUTES", null), ("REFRESH_TOKEN_HOURS", null));
        var sut = CrearSut();

        Assert.Equal(10, sut.ObtenerDuracionAccessTokenMinutos());
        Assert.Equal(24, sut.ObtenerDuracionRefreshTokenHoras());
    }

    [Fact]
    public void ObtenerDuraciones_ConConfiguracion_DevuelveValoresConfigurados()
    {
        using var env = new EnvironmentVariableScope(
            ("ACCESS_TOKEN_MINUTES", null), ("REFRESH_TOKEN_HOURS", null));
        var sut = CrearSut(Configurar(
            ("Jwt:AccessTokenMinutes", "20"),
            ("Jwt:RefreshTokenHours", "48")));

        Assert.Equal(20, sut.ObtenerDuracionAccessTokenMinutos());
        Assert.Equal(48, sut.ObtenerDuracionRefreshTokenHoras());
    }

    [Fact]
    public void ObtenerDuracionAccessTokenMinutos_ValorInvalido_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("ACCESS_TOKEN_MINUTES", null));
        var sut = CrearSut(Configurar(("Jwt:AccessTokenMinutes", "no-es-un-numero")));

        var ex = Assert.Throws<InvalidOperationException>(() => sut.ObtenerDuracionAccessTokenMinutos());

        Assert.Contains("debe ser un entero positivo", ex.Message);
    }

    [Fact]
    public void ObtenerClaveJWT_LeeConfiguracion()
    {
        using var env = new EnvironmentVariableScope(("CLAVE_JWT", null));
        var sut = CrearSut(Configurar(("JWT:ClaveJWT", "clave-simetrica")));

        Assert.Equal("clave-simetrica", sut.ObtenerClaveJWT());
    }

    [Fact]
    public void ObtenerPublicKeyFixed_SinClave_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("PUBLIC_KEY", null));
        var sut = CrearSut();

        var ex = Assert.Throws<InvalidOperationException>(() => sut.ObtenerPublicKeyFixed());

        Assert.Contains("[CONFIG ERROR] Falta la variable obligatoria: PUBLIC_KEY", ex.Message);
    }

    [Fact]
    public void ObtenerPublicKeyFixed_XmlValido_DevuelveRsa()
    {
        using var env = new EnvironmentVariableScope(("PUBLIC_KEY", null));
        using var rsa = RSA.Create(2048);
        var sut = CrearSut(Configurar(("Jwt:PublicKey", rsa.ToXmlString(false))));

        var resultado = sut.ObtenerPublicKeyFixed();

        Assert.NotNull(resultado);
        Assert.Equal(rsa.ExportParameters(false).Modulus, resultado.ExportParameters(false).Modulus);
    }

    [Fact]
    public void ObtenerPublicKeyFixed_XmlInvalido_LanzaInvalidOperationException()
    {
        using var env = new EnvironmentVariableScope(("PUBLIC_KEY", null));
        var sut = CrearSut(Configurar(("Jwt:PublicKey", "no-es-xml")));

        var ex = Assert.Throws<InvalidOperationException>(() => sut.ObtenerPublicKeyFixed());

        Assert.Contains("no es un XML RSA válido", ex.Message);
    }
}
