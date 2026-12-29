using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Authentication;
using GestorInventario.Domain.Models;
using Microsoft.Extensions.Logging;
using Moq;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication;

public class AuthServiceTests
{
    private readonly Mock<IHashService> _hash = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ICurrentUserAccessor> _currentUser = new();
    private readonly Mock<ILogger<AuthService>> _logger = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly Mock<IHybridCacheService> _cache = new();
    private readonly Mock<IRefreshTokenStore> _refreshStore = new();
    private readonly Mock<IIntentoAccesoService> _intentoAcceso = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _sut = new AuthService(
            _hash.Object, _users.Object, _currentUser.Object,
            _logger.Object, _email.Object, _cache.Object, _refreshStore.Object,
            _intentoAcceso.Object);
    }

    [Fact]
    public async Task CompletarMfaAsync_CodigoCorrecto_DevuelveOk()
    {
        _currentUser.Setup(c => c.GetClientIpAddress()).Returns("127.0.0.1");
        _cache.Setup(c => c.GetStringAsync("MFA_Attempts_127.0.0.1_7")).ReturnsAsync((string?)null);
        _cache.Setup(c => c.GetStringAsync("MFA_7")).ReturnsAsync("123456");
        _users.Setup(r => r.ObtenerUsuarioPorIdAsync(7)).ReturnsAsync(new Usuarios { Id = 7 });

        var resultado = await _sut.CompletarMfaAsync("7", "123456");

        Assert.True(resultado.Success);
        _cache.Verify(c => c.GetStringAsync("MFA_7"), Times.Once);
        _cache.Verify(c => c.RemoveAsync("MFA_7"), Times.Once);
        _cache.Verify(c => c.RemoveAsync("MFA_Attempts_127.0.0.1_7"), Times.Once);
    }

    [Fact]
    public async Task SetNewPasswordAsync_TokenInvalido_ConsultaUsuarioUnaSolaVez()
    {
        _users.Setup(r => r.ObtenerUsuarioPorIdAsync(7)).ReturnsAsync(new Usuarios
        {
            Id = 7,
            EmailVerificationToken = "token-correcto",
            FechaExpiracionContrasenaTemporal = DateTime.UtcNow.AddDays(1)
        });

        var resultado = await _sut.SetNewPasswordAsync(new SetNewPasswordDto
        {
            UserId = 7,
            Token = "token-incorrecto",
            TemporaryPassword = "temp",
            Password = "nueva"
        });

        Assert.False(resultado.Success);
        _users.Verify(r => r.ObtenerUsuarioPorIdAsync(7), Times.Once);
        _hash.Verify(h => h.Hash(It.IsAny<string>(), It.IsAny<byte[]>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetNewPasswordAsync_TokenExpiradoOSinFecha_RechazaYLimpiaElToken(bool conFechaExpirada)
    {
        var usuario = new Usuarios
        {
            Id = 7,
            EmailVerificationToken = "token-correcto",
            FechaExpiracionContrasenaTemporal = conFechaExpirada
                ? DateTime.UtcNow.AddMinutes(-1)
                : null,
            TemporaryPassword = "hash-temp"
        };
        _users.Setup(r => r.ObtenerUsuarioPorIdAsync(7)).ReturnsAsync(usuario);

        var resultado = await _sut.SetNewPasswordAsync(new SetNewPasswordDto
        {
            UserId = 7,
            Token = "token-correcto",
            TemporaryPassword = "temp",
            Password = "Nueva123!"
        });

        Assert.False(resultado.Success);
        Assert.Contains("expirado", resultado.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(usuario.EmailVerificationToken);
        Assert.Null(usuario.TemporaryPassword);
        Assert.Null(usuario.FechaExpiracionContrasenaTemporal);
        _users.Verify(r => r.ActualizarUsuarioAsync(usuario), Times.Once);
        _hash.Verify(h => h.Hash(It.IsAny<string>(), It.IsAny<byte[]>()), Times.Never);
        _hash.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
        _refreshStore.Verify(r => r.RevokeAllAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task SetNewPasswordAsync_TokenVigente_CambiaPasswordYRevocaRefresh()
    {
        var salt = new byte[] { 1, 2, 3 };
        var usuario = new Usuarios
        {
            Id = 7,
            EmailVerificationToken = "token-correcto",
            FechaExpiracionContrasenaTemporal = DateTime.UtcNow.AddMinutes(5),
            TemporaryPassword = "hash-temp",
            ResetTokenSalt = salt
        };
        _users.Setup(r => r.ObtenerUsuarioPorIdAsync(7)).ReturnsAsync(usuario);
        _hash.Setup(h => h.Hash("temp", salt)).Returns(new HashResult { Hash = "hash-temp", Salt = salt });
        _hash.Setup(h => h.Hash("Nueva123!")).Returns(new HashResult { Hash = "hash-nueva", Salt = salt });

        var resultado = await _sut.SetNewPasswordAsync(new SetNewPasswordDto
        {
            UserId = 7,
            Token = "token-correcto",
            TemporaryPassword = "temp",
            Password = "Nueva123!"
        });

        Assert.True(resultado.Success);
        Assert.Equal("hash-nueva", usuario.Password);
        Assert.True(usuario.ResetTokenUsed);
        Assert.Null(usuario.EmailVerificationToken);
        _refreshStore.Verify(r => r.RevokeAllAsync(7), Times.Once);
    }
}
