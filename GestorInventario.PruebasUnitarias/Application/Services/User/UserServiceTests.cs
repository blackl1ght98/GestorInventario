using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Services.User;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;

namespace GestorInventario.PruebasUnitarias.Application.Services.User;

public class UserServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly Mock<IRoleRepository> _roles = new();
    private readonly Mock<IHashService> _hash = new();
    private readonly Mock<IRefreshTokenStore> _refresh = new();
    private readonly UserService _sut;

    public UserServiceTests()
    {
        _sut = new UserService(
            _roles.Object,
            _hash.Object,
            _email.Object,
            _users.Object,
            new Mock<ILogger<UserService>>().Object,
            _refresh.Object);
    }

    [Fact]
    public async Task EditarUsuarioAsync_AplicaTodosLosCamposEditables()
    {
        var fechaNacimiento = new DateTime(1990, 5, 12);
        var usuario = new Usuarios
        {
            Id = 1,
            Email = "viejo@test.com",
            NombreCompleto = "Nombre viejo",
            FechaNacimiento = new DateTime(1980, 1, 1),
            Telefono = "111",
            Direccion = "Calle vieja",
            Ciudad = "Ciudad vieja",
            CodigoPostal = "00000"
        };

        var dto = new EditUserDto
        {
            Id = 1,
            Email = "viejo@test.com", // sin cambio de correo: no debe enviarse email de confirmación
            NombreCompleto = "Nombre nuevo",
            FechaNacimiento = fechaNacimiento,
            Telefono = "222",
            Direccion = "Calle nueva",
            Ciudad = "Ciudad nueva",
            CodigoPostal = "28001"
        };

        _users.Setup(r => r.ObtenerUsuarioPorIdAsync(1)).ReturnsAsync(usuario);
        _users.Setup(r => r.ActualizarUsuarioAsync(It.IsAny<Usuarios>()))
            .ReturnsAsync(OperationResult<string>.Ok(string.Empty, "Edicion realizada con exito"));

        var resultado = await _sut.EditarUsuarioAsync(dto);

        Assert.True(resultado.Success);
        _users.Verify(r => r.ActualizarUsuarioAsync(It.Is<Usuarios>(u =>
            u.Id == 1 &&
            u.Email == "viejo@test.com" &&
            u.NombreCompleto == "Nombre nuevo" &&
            u.FechaNacimiento == fechaNacimiento &&
            u.Telefono == "222" &&
            u.Direccion == "Calle nueva" &&
            u.Ciudad == "Ciudad nueva" &&
            u.CodigoPostal == "28001")), Times.Once);

        _email.Verify(e => e.SendConfirmEmailAsync(
            It.IsAny<EmailDto>(), It.IsAny<int>()), Times.Never);
    }
}
