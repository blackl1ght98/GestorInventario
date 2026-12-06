using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Rembolso;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal.Refunds;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Refunds;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Refunds;

public class RefundServiceTests
{
    private readonly Mock<IOrderRepository> _mockOrder = new();
    private readonly Mock<ICurrentUserAccessor> _mockCurrentUser = new();
    private readonly Mock<IPaypalRepository> _mockPaypalRepository = new();
    private readonly Mock<IPaymentService> _mockPaymentService = new();
    private readonly Mock<IUserRepository> _mockUser = new();
    private readonly Mock<IProductRepository> _mockProduct = new();
    private readonly Mock<IPaypalOrderService> _mockPaypalOrder = new();
    private readonly Mock<IPaypalRefundService> _mockPaypalRefund = new();
    private readonly Mock<ILogger<RefundService>> _mockLogger = new();
    private readonly RefundService _sut;

    public RefundServiceTests()
    {
        _sut = new RefundService(
            _mockOrder.Object,
            _mockCurrentUser.Object,
            _mockPaypalRepository.Object,
            _mockPaymentService.Object,
            _mockUser.Object,
            _mockProduct.Object,
            _mockPaypalOrder.Object,
            _mockPaypalRefund.Object,
            _mockLogger.Object);
    }

    [Theory]
    [InlineData(false, "RembolsoParcial")]
    [InlineData(true, "Rembolsado")]
    public async Task RealizarRembolsoParcial_EstadoDelPedido_DependeDeTodosLosDetalles(
        bool elOtroDetalleYaEstaReembolsado, string estadoEsperado)
    {
        // ObtenerDetalleParaReembolsoAsync no trae Pedido.DetallePedido, así que
        // pedidoCompleto.DetallePedido está vacío y All() daría true siempre.
        var pedido = new Pedidos
        {
            Id = 10,
            NumeroPedido = "PED-10",
            EstadoPedido = "Pagado",
            Currency = "EUR",
            IdUsuario = 1,
            FechaPedido = DateTime.UtcNow,
            EsCarrito = false,
            PayPalPaymentCaptures = new List<PayPalPaymentCaptures>
            {
                new() { PaymentId = "pay-1", CaptureId = "cap-1" }
            }
        };
        var detalle = new DetallePedido
        {
            Id = 1,
            PedidoId = 10,
            ProductoId = 20,
            Cantidad = 1,
            Producto = new Productos { Id = 20, Precio = 10m },
            Pedido = pedido
        };

        _mockOrder.Setup(r => r.ObtenerDetalleParaReembolsoAsync(1)).ReturnsAsync(detalle);
        _mockOrder.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(pedido);
        _mockCurrentUser.Setup(x => x.GetCurrentUserId()).Returns(1);
        _mockUser.Setup(r => r.ObtenerUsuarioPorId(1)).ReturnsAsync(new Usuarios
        {
            Id = 1,
            NombreCompleto = "Cliente",
            Email = "cliente@test.com"
        });

        _mockPaypalOrder.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Ok(new PayPalOrderDetailsDto
            {
                OrderId = "pay-1",
                Intent = "CAPTURE",
                Status = "COMPLETED",
                AmountCurrency = "EUR",
                Captures = new List<PayPalCaptureDto>
                {
                    new()
                    {
                        CaptureId = "cap-1",
                        Status = "COMPLETED",
                        Amount = 100m,
                        Currency = "EUR"
                    }
                },
                Refunds = new List<PayPalRefundDto>()
            }));

        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Ok(("refund-1", 12.1m)));

        _mockPaypalRepository.Setup(r => r.AgregarRembolsoAsync(It.IsAny<Rembolso>()))
            .ReturnsAsync(OperationResult<Rembolso>.Ok(new Rembolso()));
        _mockOrder.Setup(r => r.ActualizarDetallePedidoAsync(It.IsAny<DetallePedido>()))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok(detalle));

        // Aquí estaba el fallo: pedidoCompleto.DetallePedido vacío → All() == true.
        _mockOrder.Setup(r => r.ObtenerDetallesPorPedidoAsync(10))
            .ReturnsAsync(new List<DetallePedido>
            {
                new() { Id = 1, PedidoId = 10, Rembolsado = true },
                new() { Id = 2, PedidoId = 10, Rembolsado = elOtroDetalleYaEstaReembolsado }
            });

        Pedidos? pedidoGuardado = null;
        _mockOrder.Setup(r => r.ActualizarPedidoAsync(It.IsAny<Pedidos>()))
            .Callback<Pedidos>(p => pedidoGuardado = p)
            .ReturnsAsync(OperationResult<Pedidos>.Ok(pedido));

        var resultado = await _sut.RealizarRembolsoParcial(new RefundPartialDto
        {
            DetalleId = 1,
            Currency = "EUR",
            Motivo = "Prueba"
        });

        Assert.True(resultado.Success);
        Assert.NotNull(pedidoGuardado);
        Assert.Equal(estadoEsperado, pedidoGuardado!.EstadoPedido);
        _mockOrder.Verify(r => r.ObtenerDetallesPorPedidoAsync(10), Times.Once);
    }
}
