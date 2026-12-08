using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Orders;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Orders;

public class OrderServiceTests
{
    private readonly Mock<ILogger<OrderService>> _mockLogger = new();
    private readonly Mock<IOrderRepository> _mockOrderRepository = new();
    private readonly Mock<IUserRepository> _mockUserRepository = new();
    private readonly Mock<IPaypalOrderService> _mockPaypal = new();
    private readonly Mock<IPaymentRepository> _mockPaymentRepository = new();
    private readonly Mock<ICurrentUserAccessor> _mockCurrentUser = new();
    private readonly OrderService _sut;

    public OrderServiceTests()
    {
        _sut = new OrderService(
            _mockLogger.Object,
            _mockOrderRepository.Object,
            _mockUserRepository.Object,
            _mockPaypal.Object,
            _mockPaymentRepository.Object,
            _mockCurrentUser.Object);
    }

    private static Pedidos Pedido(string estado, bool conCaptura = false) => new()
    {
        Id = 42,
        NumeroPedido = "PED-42",
        FechaPedido = DateTime.UtcNow.AddDays(-2),
        EstadoPedido = estado,
        IdUsuario = 1,
        Currency = "EUR",
        EsCarrito = estado == "Carrito",
        PayPalPaymentCaptures = conCaptura
            ? new List<PayPalPaymentCaptures>
            {
                new() { PaymentId = "pay-1", CaptureId = "cap-1" }
            }
            : new List<PayPalPaymentCaptures>()
    };

    [Fact]
    public async Task EliminarPedido_EstadoCarritoSinCapturas_DevuelveStockYBorra()
    {
        // Lo que importa es el estado: si es Carrito y no hay capturas,
        // se puede eliminar y se devuelve el stock.
        var pedido = Pedido("Carrito");
        _mockOrderRepository
            .Setup(r => r.ObtenerPedidoParaEliminarAsync(42))
            .ReturnsAsync(pedido);

        var resultado = await _sut.EliminarPedido(42);

        Assert.True(resultado.Success);
        _mockOrderRepository.Verify(
            r => r.EliminarCarritoDevolviendoStockAsync(pedido), Times.Once);
    }

    [Theory]
    [InlineData("Carrito", true)]
    [InlineData("Pendiente", false)]
    [InlineData("Pagado", false)]
    [InlineData("Enviado", true)]
    [InlineData("Cancelado", false)]
    public async Task EliminarPedido_NoEsCarritoSinCapturas_DevuelveFailSinTocarNada(
        string estado, bool conCaptura)
    {
        // Un pedido real nunca se elimina, y un carrito con capturas tampoco.
        var pedido = Pedido(estado, conCaptura);
        _mockOrderRepository
            .Setup(r => r.ObtenerPedidoParaEliminarAsync(42))
            .ReturnsAsync(pedido);

        var resultado = await _sut.EliminarPedido(42);

        Assert.False(resultado.Success);
        _mockOrderRepository.Verify(
            r => r.EliminarCarritoDevolviendoStockAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task EliminarPedido_NoExiste_DevuelveFailSinTocarNada()
    {
        _mockOrderRepository
            .Setup(r => r.ObtenerPedidoParaEliminarAsync(42))
            .ReturnsAsync((Pedidos?)null);

        var resultado = await _sut.EliminarPedido(42);

        Assert.False(resultado.Success);
        _mockOrderRepository.Verify(
            r => r.EliminarCarritoDevolviendoStockAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task SincronizarDetallePagoAsync_DatosYaExistentes_NoBorraNiDuplica()
    {
        var detalles = new PayPalOrderDetailsDto
        {
            OrderId = "pay-1",
            Intent = "CAPTURE",
            Status = "COMPLETED",
            Captures = new List<PayPalCaptureDto>
            {
                new() { CaptureId = "cap-1", Status = "COMPLETED", Amount = 100m, Currency = "EUR" }
            },
            Refunds = new List<PayPalRefundDto>
            {
                new() { RefundId = "ref-1", Status = "COMPLETED", Amount = 10m, Currency = "EUR" }
            },
            Items = new List<PayPalItemDto>
            {
                new() { Name = "Producto", Sku = "SKU-1", UnitAmount = 100m, Quantity = 1, Currency = "EUR" }
            }
        };
        _mockPaypal.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Ok(detalles));

        var existente = new PayPalPaymentDetails
        {
            Id = "pay-1",
            PayPalPaymentCaptures = new List<PayPalPaymentCaptures>
            {
                new() { CaptureId = "cap-1" }
            },
            PayPalPaymentRefunds = new List<PayPalPaymentRefunds>
            {
                new() { RefundId = "ref-1" }
            },
            PayPalPaymentItems = new List<PayPalPaymentItems>
            {
                new() { ItemName = "Producto", ItemSku = "SKU-1" }
            },
            PayPalPaymentShipping = new List<PayPalPaymentShipping>()
        };
        _mockPaymentRepository.Setup(r => r.ObtenerDetallesPago("pay-1")).ReturnsAsync(existente);
        _mockPaymentRepository.Setup(r => r.ActualizarDetallePagoAsync(It.IsAny<PayPalPaymentDetails>()))
            .ReturnsAsync(OperationResult<PayPalPaymentDetails>.Ok(existente));

        var resultado = await _sut.SincronizarDetallePagoAsync("pay-1", 42);

        Assert.True(resultado.Success);
        _mockPaymentRepository.Verify(
            r => r.EliminarDetallesPagoAsync(It.IsAny<PayPalPaymentDetails>()), Times.Never);
        _mockPaymentRepository.Verify(
            r => r.AgregarCaptureAsync(It.IsAny<PayPalPaymentCaptures>()), Times.Never);
        _mockPaymentRepository.Verify(
            r => r.AgregarRefundAsync(It.IsAny<PayPalPaymentRefunds>()), Times.Never);
        _mockPaymentRepository.Verify(
            r => r.AgregarPagoItemAsync(It.IsAny<PayPalPaymentItems>()), Times.Never);
        _mockPaymentRepository.Verify(r => r.ActualizarDetallePagoAsync(existente), Times.Once);
    }
}
