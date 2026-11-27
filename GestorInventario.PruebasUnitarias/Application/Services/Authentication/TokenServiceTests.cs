using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Services.Authentication;
using GestorInventario.Domain.Models;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication;

public class TokenServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<IJwtTokenGenerator> _generatorMock = new();
    private readonly TokenService _sut;

    public TokenServiceTests()
    {
        _sut = new TokenService(_userRepositoryMock.Object, _generatorMock.Object);
    }

    private static Usuarios Usuario() => new()
    {
        Id = 7,
        Email = "user@test.com",
        IdRolNavigation = new Roles { Id = 1, Nombre = "Administrador" }
    };

    [Fact]
    public async Task GenerarToken_UsuarioNoExiste_LanzaArgumentException()
    {
        _userRepositoryMock.Setup(r => r.ObtenerUsuarioPorId(99)).ReturnsAsync((Usuarios)null!);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _sut.GenerarToken(99));

        Assert.Contains("El usuario no existe", ex.Message);
        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.IsAny<TokenUserClaimsDto>()), Times.Never);
        _generatorMock.Verify(g => g.GenerateRefreshTokenAsync(It.IsAny<TokenUserClaimsDto>()), Times.Never);
    }

    [Fact]
    public async Task GenerarToken_UsuarioExiste_GeneraAccessYRefreshYDevuelveRespuesta()
    {
        var usuario = Usuario();
        _userRepositoryMock.Setup(r => r.ObtenerUsuarioPorId(7)).ReturnsAsync(usuario);
        _generatorMock.Setup(g => g.GenerateAccessTokenAsync(It.IsAny<TokenUserClaimsDto>()))
            .ReturnsAsync("access-token");
        _generatorMock.Setup(g => g.GenerateRefreshTokenAsync(It.IsAny<TokenUserClaimsDto>()))
            .ReturnsAsync("refresh-token");

        var resultado = await _sut.GenerarToken(7);

        Assert.Equal(7, resultado.Id);
        Assert.Equal("Administrador", resultado.Rol);
        Assert.Equal("access-token", resultado.Token);
        Assert.Equal("refresh-token", resultado.RefreshToken);

        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.Is<TokenUserClaimsDto>(dto =>
            dto.usuarioId == 7 && dto.userEmail == "user@test.com" &&
            dto.nombreRol == "Administrador")), Times.Once);
        _generatorMock.Verify(g => g.GenerateRefreshTokenAsync(It.Is<TokenUserClaimsDto>(dto =>
            dto.usuarioId == 7)), Times.Once);
    }
}
