using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Authentication.Middleware;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Middleware;

public class AuthenticationStrategyTests
{
    private static readonly SymmetricSecurityKey Key =
        new(Encoding.UTF8.GetBytes("clave-de-prueba-de-al-menos-32-bytes!!"));

    private readonly Mock<ITokenValidationKeyProvider> _keyProviderMock = new();
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<IJwtTokenGenerator> _generatorMock = new();
    private readonly Mock<IJwtTokenSettings> _settingsMock = new();
    private readonly Mock<ILogger<AuthenticationStrategy>> _loggerMock = new();
    private readonly AuthenticationStrategy _sut;

    public AuthenticationStrategyTests()
    {
        _settingsMock.Setup(s => s.ObtenerIssuer()).Returns("mi-issuer");
        _settingsMock.Setup(s => s.ObtenerAudience()).Returns("mi-audience");
        _settingsMock.Setup(s => s.ObtenerDuracionAccessTokenMinutos()).Returns(15);
        _settingsMock.Setup(s => s.ObtenerDuracionRefreshTokenHoras()).Returns(24);

        _keyProviderMock.Setup(p => p.GetKeyAsync(
                It.IsAny<JwtSecurityToken>(), It.IsAny<TokenPurpose>()))
            .ReturnsAsync(Key);

        _sut = new AuthenticationStrategy(
            _keyProviderMock.Object,
            _userRepositoryMock.Object,
            _generatorMock.Object,
            _settingsMock.Object,
            _loggerMock.Object);
    }

    private static string CrearToken(string? userId, DateTime expira, SymmetricSecurityKey? key = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Email, "user@test.com") };
        if (userId is not null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
        }

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "mi-issuer",
            "mi-audience",
            claims,
            DateTime.UtcNow.AddMinutes(-10),
            expira,
            new SigningCredentials(key ?? Key, SecurityAlgorithms.HmacSha256)));
    }

    private static DefaultHttpContext ContextoConCookies(params (string Nombre, string Valor)[] cookies)
    {
        var context = new DefaultHttpContext();
        if (cookies.Length > 0)
        {
            context.Request.Headers["Cookie"] = string.Join("; ",
                cookies.Select(c => $"{c.Nombre}={c.Valor}"));
        }
        return context;
    }

    private static async Task<bool> Ejecutar(AuthenticationStrategy sut, HttpContext context)
    {
        var nextLlamado = false;
        await sut.ProcessAuthentication(context, () =>
        {
            nextLlamado = true;
            return Task.CompletedTask;
        });
        return nextLlamado;
    }

    [Fact]
    public async Task ProcessAuthentication_SinCookies_LlamaNextYNoValidaNada()
    {
        var context = ContextoConCookies();

        Assert.True(await Ejecutar(_sut, context));

        Assert.Null(context.User.Identity?.Name);
        _keyProviderMock.Verify(p => p.GetKeyAsync(
            It.IsAny<JwtSecurityToken>(), It.IsAny<TokenPurpose>()), Times.Never);
        _userRepositoryMock.Verify(r => r.ObtenerUsuarioPorId(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAuthentication_AccessValido_AsignaPrincipal()
    {
        var token = CrearToken("7", DateTime.UtcNow.AddMinutes(10));
        var context = ContextoConCookies(("auth", token));

        Assert.True(await Ejecutar(_sut, context));

        Assert.Equal("7", context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("user@test.com", context.User.FindFirst(ClaimTypes.Email)?.Value);
        _keyProviderMock.Verify(p => p.GetKeyAsync(
            It.IsAny<JwtSecurityToken>(), TokenPurpose.Access), Times.Once);
        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.IsAny<TokenUserClaimsDto>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAuthentication_AccessExpiradoConRefreshValido_RenuevaTokensYCookies()
    {
        var accessExpirado = CrearToken("7", DateTime.UtcNow.AddMinutes(-1));
        var refreshValido = CrearToken("7", DateTime.UtcNow.AddHours(1));
        var nuevoAccess = CrearToken("7", DateTime.UtcNow.AddMinutes(15));
        var nuevoRefresh = CrearToken("7", DateTime.UtcNow.AddHours(24));

        _userRepositoryMock.Setup(r => r.ObtenerUsuarioPorId(7)).ReturnsAsync(new Usuarios
        {
            Id = 7,
            Email = "user@test.com",
            IdRolNavigation = new Roles { Id = 1, Nombre = "Administrador" }
        });
        _generatorMock.Setup(g => g.GenerateAccessTokenAsync(It.IsAny<TokenUserClaimsDto>()))
            .ReturnsAsync(nuevoAccess);
        _generatorMock.Setup(g => g.GenerateRefreshTokenAsync(It.IsAny<TokenUserClaimsDto>()))
            .ReturnsAsync(nuevoRefresh);

        var context = ContextoConCookies(
            ("auth", accessExpirado), ("refreshToken", refreshValido));

        Assert.True(await Ejecutar(_sut, context));

        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.Is<TokenUserClaimsDto>(dto =>
            dto.usuarioId == 7 && dto.userEmail == "user@test.com" &&
            dto.nombreRol == "Administrador")), Times.Once);
        _generatorMock.Verify(g => g.GenerateRefreshTokenAsync(It.IsAny<TokenUserClaimsDto>()), Times.Once);

        var setCookie = context.Response.Headers["Set-Cookie"].ToString();
        Assert.Contains("auth=", setCookie);
        Assert.Contains("refreshToken=", setCookie);
        Assert.Equal("7", context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public async Task ProcessAuthentication_RefreshInvalido_BorraCookiesYRedirige()
    {
        var context = ContextoConCookies(
            ("auth", "token-no-valido"), ("refreshToken", "token-no-valido"));

        Assert.True(await Ejecutar(_sut, context));

        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal("/Auth/Login", context.Response.Headers["Location"].ToString());
        var setCookie = context.Response.Headers["Set-Cookie"].ToString();
        Assert.Contains("auth=", setCookie);
        Assert.Contains("refreshToken=", setCookie);
        _userRepositoryMock.Verify(r => r.ObtenerUsuarioPorId(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAuthentication_RefreshValidoPeroUsuarioNoExiste_Redirige()
    {
        var refreshValido = CrearToken("99", DateTime.UtcNow.AddHours(1));
        _userRepositoryMock.Setup(r => r.ObtenerUsuarioPorId(99)).ReturnsAsync((Usuarios)null!);
        var context = ContextoConCookies(("refreshToken", refreshValido));

        Assert.True(await Ejecutar(_sut, context));

        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal("/Auth/Login", context.Response.Headers["Location"].ToString());
        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.IsAny<TokenUserClaimsDto>()), Times.Never);
    }

    [Fact]
    public async Task ProcessAuthentication_ProveedorDeClaveFalla_LlamaNextSinRomper()
    {
        var token = CrearToken("7", DateTime.UtcNow.AddMinutes(10));
        _keyProviderMock.Setup(p => p.GetKeyAsync(
                It.IsAny<JwtSecurityToken>(), It.IsAny<TokenPurpose>()))
            .ThrowsAsync(new InvalidOperationException("clave no disponible"));
        var context = ContextoConCookies(("auth", token));

        Assert.True(await Ejecutar(_sut, context));

        Assert.Null(context.User.FindFirst(ClaimTypes.NameIdentifier));
    }
}
