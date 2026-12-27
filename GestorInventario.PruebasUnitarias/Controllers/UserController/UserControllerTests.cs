using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Shared.Utilities;
using GestorInventario.ViewModels.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using UserControllerReal = GestorInventario.Controllers.UserController.UserController;

namespace GestorInventario.PruebasUnitarias.Controllers.UserController;

public class UserControllerTests
{
    private readonly Mock<ILogger<UserControllerReal>> _loggerMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly Mock<IUserService> _userServiceMock = new();
    private readonly Mock<IPolicyExecutor> _policyExecutorMock = new();
    private readonly Mock<IPaginationService> _paginationMock = new();
    private readonly Mock<ICurrentUserAccessor> _currentUserMock = new();
    private readonly UserControllerReal _sut;

    public UserControllerTests()
    {
        _sut = new UserControllerReal(
            _loggerMock.Object,
            _unitOfWorkMock.Object,
            _userServiceMock.Object,
            _policyExecutorMock.Object,
            _paginationMock.Object,
            _currentUserMock.Object);

        _currentUserMock.Setup(x => x.GetCurrentUserId()).Returns(7);
        _currentUserMock.Setup(x => x.IsAdmin()).Returns(false);
        _sut.ControllerContext = CreateControllerContext();
    }

    private static ControllerContext CreateControllerContext()
    {
        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddControllers();
        services.AddRouting();
        services.AddSingleton<ITempDataProvider, StubTempDataProvider>();
        services.AddSingleton<ITempDataDictionaryFactory, TempDataDictionaryFactory>();
        httpContext.RequestServices = services.BuildServiceProvider();
        return new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new RouteData(),
            ActionDescriptor = new ControllerActionDescriptor()
        };
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }

    private static EditUserFormViewModel CrearModelo(int id) => new()
    {
        Id = id,
        Email = "user@test.com",
        NombreCompleto = "Usuario de Prueba",
        FechaNacimiento = new DateTime(1990, 1, 1),
        Telefono = "600112233",
        Direccion = "Calle Falsa 123",
        Ciudad = "Madrid",
        CodigoPostal = "28001",
        EsEdicionPropia = id == 7
    };

    [Fact]
    public async Task Edit_GET_OtroUsuarioNoAdmin_Rechaza()
    {
        var resultado = await _sut.Edit(5);

        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.Equal("Error", redirect.ActionName);
        _unitOfWorkMock.Verify(u => u.UserRepository, Times.Never);
    }

    [Fact]
    public async Task Edit_POST_OtroUsuarioNoAdmin_RechazaYNoEdita()
    {
        var model = CrearModelo(id: 5);

        var resultado = await _sut.Edit(model);

        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.Equal("Error", redirect.ActionName);
        _userServiceMock.Verify(s => s.EditarUsuarioAsync(It.IsAny<EditUserDto>()), Times.Never);
    }

    [Fact]
    public async Task Edit_POST_UsuarioPropio_PasaElCheckYEdita()
    {
        var model = CrearModelo(id: 7);
        _userServiceMock.Setup(s => s.EditarUsuarioAsync(It.IsAny<EditUserDto>()))
            .ReturnsAsync(OperationResult<string>.Ok("Usuario actualizado correctamente"));

        var resultado = await _sut.Edit(model);

        _userServiceMock.Verify(s => s.EditarUsuarioAsync(It.IsAny<EditUserDto>()), Times.Once);
        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal(nameof(UserControllerReal.Edit), redirect.ActionName);
    }
}
