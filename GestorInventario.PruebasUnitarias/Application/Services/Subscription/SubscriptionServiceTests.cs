using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Services.Subscription;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Subscription;

public class SubscriptionServiceTests
{
    private const string SubscriptionId = "SUB-1";

    private static (SubscriptionService Service, Mock<IPaypalRepository> Repositorio)
        CrearSut(string estadoActual)
    {
        var repositorio = new Mock<IPaypalRepository>();
        repositorio.Setup(r => r.ObtenerSubscriptionIdAsync(SubscriptionId))
            .ReturnsAsync(new SubscriptionDetails
            {
                SubscriptionId = SubscriptionId,
                Status = estadoActual
            });
        repositorio.Setup(r => r.ActualizarDetallesSubscripcionAsync(It.IsAny<SubscriptionDetails>()))
            .ReturnsAsync(OperationResult<SubscriptionDetails>.Ok());

        var service = new SubscriptionService(
            repositorio.Object,
            new Mock<ILogger<SubscriptionService>>().Object);

        return (service, repositorio);
    }

    [Theory]
    [InlineData("APPROVED", EstadoSuscripcion.ACTIVE)]
    [InlineData("SUSPENDED", EstadoSuscripcion.ACTIVE)]
    [InlineData("CANCELLED", EstadoSuscripcion.ACTIVE)]
    [InlineData("ACTIVE", EstadoSuscripcion.SUSPENDED)]
    [InlineData("ACTIVE", EstadoSuscripcion.CANCELLED)]
    [InlineData("SUSPENDED", EstadoSuscripcion.CANCELLED)]
    public async Task UpdateSubscriptionStatusAsync_TransicionValida_GuardaElCodigoDelEnum(
        string estadoActual, EstadoSuscripcion estadoNuevo)
    {
        var (service, repositorio) = CrearSut(estadoActual);

        await service.UpdateSubscriptionStatusAsync(SubscriptionId, estadoNuevo);

        repositorio.Verify(r => r.ActualizarDetallesSubscripcionAsync(
            It.Is<SubscriptionDetails>(s => s.Status == estadoNuevo.ToString())), Times.Once);
    }

    [Fact]
    public async Task UpdateSubscriptionStatusAsync_ActivarYaActiva_NoEscribe()
    {
        var (service, repositorio) = CrearSut("ACTIVE");

        await service.UpdateSubscriptionStatusAsync(SubscriptionId, EstadoSuscripcion.ACTIVE);

        repositorio.Verify(
            r => r.ActualizarDetallesSubscripcionAsync(It.IsAny<SubscriptionDetails>()),
            Times.Never);
    }

    [Theory]
    [InlineData("SUSPENDED", EstadoSuscripcion.SUSPENDED)]
    [InlineData("CANCELLED", EstadoSuscripcion.CANCELLED)]
    [InlineData("CANCELLED", EstadoSuscripcion.SUSPENDED)]
    [InlineData("ACTIVE", EstadoSuscripcion.EXPIRED)]
    [InlineData("APPROVED", EstadoSuscripcion.CANCELLED)]
    public async Task UpdateSubscriptionStatusAsync_TransicionNoValida_NoEscribe(
        string estadoActual, EstadoSuscripcion estadoNuevo)
    {
        var (service, repositorio) = CrearSut(estadoActual);

        await service.UpdateSubscriptionStatusAsync(SubscriptionId, estadoNuevo);

        repositorio.Verify(
            r => r.ActualizarDetallesSubscripcionAsync(It.IsAny<SubscriptionDetails>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateSubscriptionStatusAsync_EstadoDesconocidoEnBd_NoEscribe()
    {
        var (service, repositorio) = CrearSut("ESTADO_FUTURO_DE_PAYPAL");

        await service.UpdateSubscriptionStatusAsync(SubscriptionId, EstadoSuscripcion.ACTIVE);

        repositorio.Verify(
            r => r.ActualizarDetallesSubscripcionAsync(It.IsAny<SubscriptionDetails>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateSubscriptionStatusAsync_SuscripcionInexistente_NoEscribe()
    {
        var repositorio = new Mock<IPaypalRepository>();
        repositorio.Setup(r => r.ObtenerSubscriptionIdAsync(SubscriptionId))
            .ReturnsAsync((SubscriptionDetails)null!);
        var service = new SubscriptionService(
            repositorio.Object,
            new Mock<ILogger<SubscriptionService>>().Object);

        await service.UpdateSubscriptionStatusAsync(SubscriptionId, EstadoSuscripcion.ACTIVE);

        repositorio.Verify(
            r => r.ActualizarDetallesSubscripcionAsync(It.IsAny<SubscriptionDetails>()),
            Times.Never);
    }

    [Theory]
    [InlineData("ACTIVE", EstadoSuscripcion.ACTIVE)]
    [InlineData("cancelled", EstadoSuscripcion.CANCELLED)]
    [InlineData("ESTADO_FUTURO_DE_PAYPAL", null)]
    public void ToEstadoSuscripcion_ConvierteCodigosYRechazaDesconocidos(
        string texto, EstadoSuscripcion? esperado)
    {
        Assert.Equal(esperado, texto.ToEstadoSuscripcion());
    }
}
