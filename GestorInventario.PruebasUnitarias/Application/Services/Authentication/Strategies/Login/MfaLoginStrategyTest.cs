using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Infrastructure.Authentication.Login;
using GestorInventario.Shared.Utilities;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication.Strategies.Login;

public class MfaLoginStrategyTest
{
    private readonly Mock<IAuthService> _authServiceMock = new();
    private readonly Mock<IPolicyExecutor> _policyExecutorMock = new();
    private readonly Mock<IHybridCacheService> _cacheMock = new();
    private readonly Mock<IEmailService> _emailServiceMock = new();
    private readonly MfaLoginStrategy _sut;

    public MfaLoginStrategyTest()
    {
        _sut = new MfaLoginStrategy(
            _authServiceMock.Object,
            _policyExecutorMock.Object,
            _cacheMock.Object,
            _emailServiceMock.Object);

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
    public async Task AuthenticateAsync_LoginFallido_NoEnviaCodigoNiCachea()
    {
        var modelo = CrearModelo();
        _authServiceMock.Setup(a => a.LoginAsync(modelo))
            .ReturnsAsync(OperationResult<(int, string)>.Fail("Credenciales incorrectas"));

        var resultado = await _sut.AuthenticateAsync(modelo);

        Assert.False(resultado.IsSuccess);
        Assert.Equal("Credenciales incorrectas", resultado.Message);
        _cacheMock.Verify(c => c.SetStringAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan?>()), Times.Never);
        _emailServiceMock.Verify(e => e.SendMfaCodeEmailAsync(
            It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task AuthenticateAsync_LoginExitoso_GeneraCodigoCacheaYEnviaEmail()
    {
        var modelo = CrearModelo();
        _authServiceMock.Setup(a => a.LoginAsync(modelo))
            .ReturnsAsync(OperationResult<(int, string)>.Ok((42, "test@test.com")));
        _emailServiceMock.Setup(e => e.SendMfaCodeEmailAsync(
                It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(OperationResult<string>.Ok("Código MFA enviado"));

        var resultado = await _sut.AuthenticateAsync(modelo);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(42, resultado.Data!.Id);
        Assert.True(resultado.Data.RequiresMfa);

        _cacheMock.Verify(c => c.SetStringAsync(
                "MFA_42",
                It.Is<string>(codigo => codigo.Length == 6 && codigo.All(char.IsDigit)),
                TimeSpan.FromMinutes(5)),
            Times.Once);

        _emailServiceMock.Verify(e => e.SendMfaCodeEmailAsync(
                "test@test.com",
                It.Is<string>(codigo => codigo.Length == 6 && codigo.All(char.IsDigit))),
            Times.Once);
    }
}
