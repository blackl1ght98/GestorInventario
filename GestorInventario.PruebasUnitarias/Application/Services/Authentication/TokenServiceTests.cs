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
    public async Task GenerarToken_UsuarioNoExiste_DevuelveFail()
    {
        _userRepositoryMock.Setup(r => r.ObtenerUsuarioPorId(99)).ReturnsAsync((Usuarios)null!);

        var resultado = await _sut.GenerarToken(99);

        Assert.False(resultado.Success);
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

        Assert.True(resultado.Success);
        var datos = resultado.Unwrap();
        Assert.Equal(7, datos.Id);
        Assert.Equal("Administrador", datos.Rol);
        Assert.Equal("access-token", datos.Token);
        Assert.Equal("refresh-token", datos.RefreshToken);

        _generatorMock.Verify(g => g.GenerateAccessTokenAsync(It.Is<TokenUserClaimsDto>(dto =>
            dto.usuarioId == 7 && dto.userEmail == "user@test.com" &&
            dto.nombreRol == "Administrador")), Times.Once);
        _generatorMock.Verify(g => g.GenerateRefreshTokenAsync(It.Is<TokenUserClaimsDto>(dto =>
            dto.usuarioId == 7)), Times.Once);
    }
}
