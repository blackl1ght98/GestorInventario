using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.Interfaces.EmailServices;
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
    private readonly Mock<IPedidoRepository> _mockOrder = new();
    private readonly Mock<ICurrentUserAccessor> _mockCurrentUser = new();
    private readonly Mock<IPaypalRepository> _mockPaypalRepository = new();
    private readonly Mock<IPaymentService> _mockPaymentService = new();
    private readonly Mock<IUserRepository> _mockUser = new();
    private readonly Mock<IProductRepository> _mockProduct = new();
    private readonly Mock<IPaypalOrderService> _mockPaypalOrder = new();
    private readonly Mock<IPaypalRefundService> _mockPaypalRefund = new();
    private readonly Mock<IEmailService> _mockEmail = new();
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
            _mockEmail.Object,
            _mockLogger.Object);
    }

    private (Pedidos Pedido, DetallePedido Detalle) ConfigurarMocks()
    {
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
        _mockUser.Setup(r => r.ObtenerUsuarioPorIdAsync(1)).ReturnsAsync(new Usuarios
        {
            Id = 1,
            NombreCompleto = "Cliente",
            Email = "cliente@test.com"
        });

        _mockPaypalOrder.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Ok(OrderDetails()));

        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Ok(("refund-1", 12.1m)));

        _mockPaypalRepository.Setup(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()))
            .ReturnsAsync(OperationResult<LogRembolso>.Ok(new LogRembolso()));
        _mockOrder.Setup(r => r.ActualizarDetallePedidoAsync(It.IsAny<DetallePedido>()))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok(detalle));
        _mockOrder.Setup(r => r.ObtenerDetallesPorPedidoAsync(10))
            .ReturnsAsync(new List<DetallePedido>
            {
                new() { Id = 1, PedidoId = 10, Rembolsado = true },
                new() { Id = 2, PedidoId = 10, Rembolsado = false }
            });
        _mockOrder.Setup(r => r.ActualizarPedidoAsync(It.IsAny<Pedidos>()))
            .ReturnsAsync(OperationResult<Pedidos>.Ok(pedido));

        return (pedido, detalle);
    }

    private static PayPalOrderDetailsDto OrderDetails() => new()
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
    };

    private static RefundPartialDto Request() => new()
    {
        DetalleId = 1,
        Currency = "EUR",
        Motivo = "Prueba"
    };

    [Theory]
    [InlineData(false, "RembolsoParcial")]
    [InlineData(true, "Rembolsado")]
    public async Task RealizarRembolsoParcial_EstadoDelPedido_DependeDeTodosLosDetalles(
        bool elOtroDetalleYaEstaReembolsado, string estadoEsperado)
    {
        // ObtenerDetalleParaReembolsoAsync no trae Pedido.DetallePedido, así que
        // pedidoCompleto.DetallePedido está vacío y All() daría true siempre.
        var (pedido, _) = ConfigurarMocks();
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

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.True(resultado.Success);
        Assert.NotNull(pedidoGuardado);
        Assert.Equal(estadoEsperado, pedidoGuardado!.EstadoPedido);
        _mockOrder.Verify(r => r.ObtenerDetallesPorPedidoAsync(10), Times.Once);
    }

    [Fact]
    public async Task RealizarRembolsoParcial_RefundCaptureFalla_PropagaMensajeYNoEscribeEnBD()
    {
        ConfigurarMocks();
        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Fail("PayPal caído"));

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.False(resultado.Success);
        Assert.Equal("PayPal caído", resultado.Message);
        _mockPaypalRepository.Verify(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()), Times.Never);
        _mockOrder.Verify(r => r.ActualizarPedidoAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task RealizarRembolsoParcial_DetallesDePagoFalla_PropagaMensajeYNoLlamaARefund()
    {
        ConfigurarMocks();
        _mockPaypalOrder.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Fail("Order no encontrado"));

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.False(resultado.Success);
        Assert.Equal("Order no encontrado", resultado.Message);
        _mockPaypalRefund.Verify(s => s.RefundCaptureAsync(
            It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task RealizarRembolsoParcial_FalsoPositivoConReembolsoExistente_UsaEseRefundId()
    {
        ConfigurarMocks();
        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Fail("REFUND_AMOUNT_EXCEEDED"));
        _mockPaypalRefund.Setup(s => s.VerificarReembolsoExistenteAsync(
                It.IsAny<PayPalOrderDetailsDto>(), It.IsAny<decimal>()))
            .ReturnsAsync(true);
        _mockPaypalRefund.Setup(s => s.ObtenerRefundIdPorMonto(
                It.IsAny<PayPalOrderDetailsDto>(), It.IsAny<decimal>()))
            .Returns("refund-existente");

        LogRembolso? rembolsoGuardado = null;
        _mockPaypalRepository.Setup(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()))
            .Callback<LogRembolso>(r => rembolsoGuardado = r)
            .ReturnsAsync(OperationResult<LogRembolso>.Ok(new LogRembolso()));

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.True(resultado.Success);
        Assert.NotNull(rembolsoGuardado);
        Assert.Equal("refund-existente", rembolsoGuardado!.RefundIdPayPal);
        _mockPaypalOrder.Verify(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"), Times.Exactly(2));
    }

    [Fact]
    public async Task RealizarRembolsoParcial_FalsoPositivoYVerificacionFalla_MantieneElPrefijoDelMensaje()
    {
        ConfigurarMocks();
        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Fail("REFUND_AMOUNT_EXCEEDED"));
        _mockPaypalOrder.SetupSequence(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Ok(OrderDetails()))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Fail("Order no encontrado"));

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.False(resultado.Success);
        Assert.Equal("Error al verificar estado en PayPal: Order no encontrado", resultado.Message);
        _mockPaypalRepository.Verify(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()), Times.Never);
    }

    [Fact]
    public async Task RealizarRembolsoParcial_FalsoPositivoSinReembolsoPrevio_FallaConMensajePropio()
    {
        ConfigurarMocks();
        _mockPaypalRefund.Setup(s => s.RefundCaptureAsync(
                It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<(string RefundId, decimal AmountRefunded)>.Fail("UnprocessableEntity"));
        _mockPaypalRefund.Setup(s => s.VerificarReembolsoExistenteAsync(
                It.IsAny<PayPalOrderDetailsDto>(), It.IsAny<decimal>()))
            .ReturnsAsync(false);

        var resultado = await _sut.RealizarRembolsoParcial(Request());

        Assert.False(resultado.Success);
        Assert.Equal("El monto excede el disponible.", resultado.Message);
        _mockPaypalRepository.Verify(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()), Times.Never);
    }

    [Fact]
    public async Task EjecutarReembolsoTotal_DetallesDePagoFalla_DevuelveFailSinLanzarExcepcion()
    {
        var pedido = new Pedidos
        {
            Id = 10,
            NumeroPedido = "PED-10",
            EstadoPedido = "Pagado",
            Currency = "EUR",
            IdUsuario = 1,
            FechaPedido = DateTime.UtcNow,
            EsCarrito = false
        };

        _mockOrder.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(pedido);
        _mockOrder.Setup(r => r.ObtenerDetallesPorPedidoAsync(10))
            .ReturnsAsync(new List<DetallePedido>
            {
                new() { Id = 1, PedidoId = 10, ProductoId = 20, Cantidad = 1, Rembolsado = false }
            });
        _mockOrder.Setup(r => r.ObtenerCapturasPorPedidoAsync(10))
            .ReturnsAsync(new List<PayPalPaymentCaptures>
            {
                new() { PaymentId = "pay-1", CaptureId = "cap-1" }
            });
        _mockProduct.Setup(r => r.ObtenerProductosPorIdsAsync(It.IsAny<IEnumerable<int>>()))
            .ReturnsAsync(new List<Productos> { new() { Id = 20, Precio = 10m } });
        _mockPaypalOrder.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Fail("Order no encontrado"));

        var resultado = await _sut.EjecutarReembolsoTotalAsync(new RefundTotalRequestDto
        {
            PedidoId = 10,
            Currency = "EUR"
        });

        Assert.False(resultado.Success);
        Assert.Equal("Order no encontrado", resultado.Message);
        _mockPaypalRefund.Verify(s => s.RefundCaptureAsync(
            It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    private static RefundFormDto FormularioReembolso() => new()
    {
        NumeroPedido = "PED-10",
        NombreCliente = "Cliente",
        EmailCliente = "cliente@test.com",
        MotivoRembolso = "Prueba"
    };

    [Fact]
    public async Task RefundFormAsync_PedidoAjenoNoAdmin_FallaConMensajeDePermiso()
    {
        var pedido = new Pedidos
        {
            Id = 10,
            NumeroPedido = "PED-10",
            IdUsuario = 99,
            EstadoPedido = "Pagado",
            PayPalPaymentCaptures = new List<PayPalPaymentCaptures>
            {
                new() { PaymentId = "pay-1", CaptureId = "cap-1" }
            }
        };
        _mockOrder.Setup(r => r.ObtenerNumeroPedidoAsync("PED-10")).ReturnsAsync(pedido);
        _mockCurrentUser.Setup(x => x.GetCurrentUserId()).Returns(7);
        _mockCurrentUser.Setup(x => x.IsAdmin()).Returns(false);

        var resultado = await _sut.RefundFormAsync(FormularioReembolso());

        Assert.False(resultado.Success);
        Assert.Equal("No puedes solicitar el reembolso de un pedido que no es tuyo.", resultado.Message);
        _mockPaypalOrder.Verify(s => s.ObtenerDetallesPagoEjecutadoAsync(It.IsAny<string>()), Times.Never);
        _mockPaymentService.Verify(s => s.ProcesarRembolsoAsync(
            It.IsAny<PayPalOrderDetailsDto>(), It.IsAny<int>(), It.IsAny<RefundFormDto>(),
            It.IsAny<int>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task RefundFormAsync_PedidoAjenoAdmin_NoFallaPorPermiso()
    {
        var pedido = new Pedidos
        {
            Id = 10,
            NumeroPedido = "PED-10",
            IdUsuario = 99,
            EstadoPedido = "Pagado",
            PayPalPaymentCaptures = new List<PayPalPaymentCaptures>
            {
                new() { PaymentId = "pay-1", CaptureId = "cap-1" }
            }
        };
        _mockOrder.Setup(r => r.ObtenerNumeroPedidoAsync("PED-10")).ReturnsAsync(pedido);
        _mockCurrentUser.Setup(x => x.GetCurrentUserId()).Returns(7);
        _mockCurrentUser.Setup(x => x.IsAdmin()).Returns(true);
        _mockCurrentUser.Setup(x => x.GetCurrentUserEmail()).Returns("admin@test.com");
        _mockPaypalOrder.Setup(s => s.ObtenerDetallesPagoEjecutadoAsync("pay-1"))
            .ReturnsAsync(OperationResult<PayPalOrderDetailsDto>.Ok(OrderDetails()));
        _mockPaymentService.Setup(s => s.ProcesarRembolsoAsync(
                It.IsAny<PayPalOrderDetailsDto>(), It.IsAny<int>(), It.IsAny<RefundFormDto>(),
                It.IsAny<int>(), It.IsAny<string?>()))
            .ReturnsAsync(OperationResult<string>.Ok("Reembolso procesado"));

        var resultado = await _sut.RefundFormAsync(FormularioReembolso());

        Assert.True(resultado.Success);
        Assert.DoesNotContain("permiso", resultado.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        _mockPaymentService.Verify(s => s.ProcesarRembolsoAsync(
            It.IsAny<PayPalOrderDetailsDto>(), 7, It.IsAny<RefundFormDto>(), 10, "admin@test.com"), Times.Once);
    }
}
