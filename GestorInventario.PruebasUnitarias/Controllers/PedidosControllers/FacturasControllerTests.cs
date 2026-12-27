using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Controllers.PedidosControllers;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Controllers.PedidosControllers;

public class FacturasControllerTests
{
    private readonly Mock<IPdfService> _pdfMock = new();
    private readonly Mock<ICurrentUserAccessor> _currentUserMock = new();
    private readonly Mock<IEmailService> _emailMock = new();
    private readonly Mock<ILogger<FacturasController>> _loggerMock = new();
    private readonly Mock<IPedidoRepository> _pedidoRepoMock = new();
    private readonly FacturasController _sut;

    public FacturasControllerTests()
    {
        _sut = new FacturasController(
            _pdfMock.Object,
            _currentUserMock.Object,
            _emailMock.Object,
            _loggerMock.Object,
            _pedidoRepoMock.Object);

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

    private static Pedidos PedidoDe(int idUsuario) => new()
    {
        Id = 5,
        NumeroPedido = "PED-5",
        IdUsuario = idUsuario,
        EstadoPedido = "Pagado",
        Currency = "EUR",
        FechaPedido = DateTime.UtcNow,
        EsCarrito = false
    };

    [Fact]
    public async Task DownloadInvoice_PagoSinPedidoAsociado_RechazaFailClosed()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoIdPorPaymentIdAsync("pay-1")).ReturnsAsync((int?)null);

        var resultado = await _sut.DownloadInvoice("pay-1");

        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.Equal("Error", redirect.ActionName);
        _pdfMock.Verify(p => p.GenerarFacturaPagoEjecutadoAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task DownloadInvoice_PagoDeOtroUsuario_Rechaza()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoIdPorPaymentIdAsync("pay-1")).ReturnsAsync(5);
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(5)).ReturnsAsync(PedidoDe(99));

        var resultado = await _sut.DownloadInvoice("pay-1");

        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.Equal("Error", redirect.ActionName);
        _pdfMock.Verify(p => p.GenerarFacturaPagoEjecutadoAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task DownloadInvoice_PagoPropio_GeneraFactura()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoIdPorPaymentIdAsync("pay-1")).ReturnsAsync(5);
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(5)).ReturnsAsync(PedidoDe(7));
        var bytes = new byte[] { 1, 2, 3 };
        _pdfMock.Setup(p => p.GenerarFacturaPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<byte[]>.Ok(bytes, "Factura generada correctamente"));

        var resultado = await _sut.DownloadInvoice("pay-1");

        var file = Assert.IsType<FileContentResult>(resultado);
        Assert.Equal(bytes, file.FileContents);
    }

    [Fact]
    public async Task SendInvoiceByEmail_PagoDeOtroUsuario_Rechaza()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoIdPorPaymentIdAsync("pay-1")).ReturnsAsync(5);
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(5)).ReturnsAsync(PedidoDe(99));

        var resultado = await _sut.SendInvoiceByEmail("pay-1");

        var redirect = Assert.IsType<RedirectToActionResult>(resultado);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.Equal("Error", redirect.ActionName);
        _emailMock.Verify(e => e.SendInvoiceEmailAsync(It.IsAny<EmailDto>(), It.IsAny<string>()), Times.Never);
    }
}
