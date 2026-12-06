using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Orders;
using GestorInventario.Domain.Models;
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
}
