using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Infrastructure.Authentication.Login;
using GestorInventario.Shared.Utilities;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication.Strategies.Login;

public class StandardLoginStrategyTest
{
    private readonly Mock<IAuthService> _authServiceMock = new();
    private readonly Mock<IPolicyExecutor> _policyExecutorMock = new();
    private readonly StandardLoginStrategy _sut;

    public StandardLoginStrategyTest()
    {
        _sut = new StandardLoginStrategy(_authServiceMock.Object, _policyExecutorMock.Object);

        _policyExecutorMock
            .Setup(p => p.ExecutePolicyAsync(It.IsAny<Func<Task<OperationResult<(int, string)>>>>()))
            .Returns<Func<Task<OperationResult<(int, string)>>>>(func => func());
    }

    private static LoginDto CrearModelo() => new()
    {
        Email = "test@test.com",
        Password = "123456789"
    };

    [Fact]
    public async Task AuthenticateAsync_LoginFallido_RetornaFail()
    {
        var modelo = CrearModelo();
        _authServiceMock.Setup(a => a.Login(modelo.Email, modelo))
            .ReturnsAsync(OperationResult<(int, string)>.Fail("Credenciales incorrectas"));

        var resultado = await _sut.AuthenticateAsync(modelo);

        Assert.False(resultado.IsSuccess);
        Assert.Equal("Credenciales incorrectas", resultado.Message);
        Assert.Null(resultado.Data);
    }

    [Fact]
    public async Task AuthenticateAsync_LoginExitoso_RetornaOkSinRequerirMfa()
    {
        var modelo = CrearModelo();
        _authServiceMock.Setup(a => a.Login(modelo.Email, modelo))
            .ReturnsAsync(OperationResult<(int, string)>.Ok((1, "test@test.com")));

        var resultado = await _sut.AuthenticateAsync(modelo);

        Assert.True(resultado.IsSuccess);
        Assert.Equal("Login exitoso", resultado.Message);
        Assert.Equal(1, resultado.Data!.Id);
        Assert.False(resultado.Data.RequiresMfa);
    }
}
