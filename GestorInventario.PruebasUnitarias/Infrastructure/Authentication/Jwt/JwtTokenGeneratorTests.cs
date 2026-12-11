using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

public class JwtTokenGeneratorTests
{
    private readonly Mock<IJwtTokenSettings> _settingsMock = new();
    private readonly Mock<ISigningCredentialsProvider> _providerMock = new();
    private readonly Mock<IRefreshTokenStore> _refreshStoreMock = new();
    private readonly JwtTokenGenerator _sut;

    private static readonly SymmetricSecurityKey Key =
        new(Encoding.UTF8.GetBytes("clave-de-prueba-de-al-menos-32-bytes!!"));

    public JwtTokenGeneratorTests()
    {
        _settingsMock.Setup(s => s.ObtenerIssuer()).Returns("mi-issuer");
        _settingsMock.Setup(s => s.ObtenerAudience()).Returns("mi-audience");
        _settingsMock.Setup(s => s.CrearClaims(It.IsAny<TokenUserClaimsDto>()))
            .Returns(new[]
            {
                new Claim(ClaimTypes.Email, "user@test.com"),
                new Claim(ClaimTypes.Role, "Administrador"),
                new Claim(ClaimTypes.NameIdentifier, "42")
            });
        _settingsMock.Setup(s => s.ObtenerDuracionAccessTokenMinutos()).Returns(15);
        _settingsMock.Setup(s => s.ObtenerDuracionRefreshTokenHoras()).Returns(24);

        _providerMock.Setup(p => p.GetCredentialsAsync(
                It.IsAny<TokenUserClaimsDto>(), It.IsAny<TokenPurpose>()))
            .ReturnsAsync(new SigningCredentials(Key, SecurityAlgorithms.HmacSha256));

        _sut = new JwtTokenGenerator(_settingsMock.Object, _providerMock.Object,
            _refreshStoreMock.Object);
    }

    private static TokenUserClaimsDto Usuario() => new()
    {
        usuarioId = 42,
        userEmail = "user@test.com",
        nombreRol = "Administrador"
    };

    private static JwtSecurityToken Leer(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    [Fact]
    public async Task GenerateAccessTokenAsync_GeneraTokenConClaimsYExpiracionConfigurada()
    {
        var antes = DateTime.UtcNow;

        var token = Leer(await _sut.GenerateAccessTokenAsync(Usuario()));

        Assert.Equal("mi-issuer", token.Issuer);
        Assert.Contains("mi-audience", token.Audiences);
        Assert.Equal("user@test.com",
            token.Claims.First(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal("42",
            token.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("access", token.Claims.First(c => c.Type == JwtTokenConstants.PurposeClaim).Value);
        Assert.InRange(token.ValidTo, antes.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
        _providerMock.Verify(p => p.GetCredentialsAsync(
            It.IsAny<TokenUserClaimsDto>(), TokenPurpose.Access), Times.Once);
    }

    [Fact]
    public async Task GenerateRefreshTokenAsync_GeneraTokenConExpiracionEnHoras()
    {
        var antes = DateTime.UtcNow;

        var token = Leer(await _sut.GenerateRefreshTokenAsync(Usuario()));

        Assert.InRange(token.ValidTo, antes.AddHours(23), DateTime.UtcNow.AddHours(25));
        _providerMock.Verify(p => p.GetCredentialsAsync(
            It.IsAny<TokenUserClaimsDto>(), TokenPurpose.Refresh), Times.Once);

        var jti = token.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value;
        Assert.Equal("refresh", token.Claims.First(c => c.Type == JwtTokenConstants.PurposeClaim).Value);
        Assert.True(Guid.TryParseExact(jti, "N", out _));
        _refreshStoreMock.Verify(
            s => s.RegisterAsync(42, jti, TimeSpan.FromHours(24) + TimeSpan.FromMinutes(5)),
            Times.Once);
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_NoRegistraRefreshToken()
    {
        await _sut.GenerateAccessTokenAsync(Usuario());

        _refreshStoreMock.Verify(
            s => s.RegisterAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<TimeSpan>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ProveedorFalla_PropagaExcepcion()
    {
        var usuario = Usuario();
        _providerMock.Setup(p => p.GetCredentialsAsync(usuario, TokenPurpose.Access))
            .ThrowsAsync(new InvalidOperationException("sin credenciales"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.GenerateAccessTokenAsync(usuario));

        Assert.Equal("sin credenciales", ex.Message);
    }
}
