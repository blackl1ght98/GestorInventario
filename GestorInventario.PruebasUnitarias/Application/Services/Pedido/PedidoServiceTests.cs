using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Pedido;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;

namespace GestorInventario.PruebasUnitarias.Application.Services.Pedido;

public class PedidoServiceTests
{
    private readonly Mock<ILogger<PedidoService>> _loggerMock = new();
    private readonly Mock<IPedidoRepository> _pedidoRepoMock = new();
    private readonly Mock<IUserRepository> _userRepoMock = new();
    private readonly Mock<IPaypalOrderService> _paypalOrderServiceMock = new();
    private readonly Mock<IPaymentRepository> _paymentRepoMock = new();
    private readonly Mock<ICurrentUserAccessor> _currentUserMock = new();
    private readonly PedidoService _sut;

    public PedidoServiceTests()
    {
        _sut = new PedidoService(
            _loggerMock.Object,
            _pedidoRepoMock.Object,
            _userRepoMock.Object,
            _paypalOrderServiceMock.Object,
            _paymentRepoMock.Object,
            _currentUserMock.Object);

        _currentUserMock.Setup(x => x.GetCurrentUserId()).Returns(7);
        _currentUserMock.Setup(x => x.IsAdmin()).Returns(false);
    }

    private static Pedidos CrearPedido(int idUsuario = 99, string estado = "Pendiente") => new()
    {
        Id = 10,
        NumeroPedido = "PED-10",
        IdUsuario = idUsuario,
        EstadoPedido = estado,
        Currency = "EUR",
        FechaPedido = DateTime.UtcNow,
        EsCarrito = false
    };

    [Fact]
    public async Task ObtenerDetallesPedidoAsync_PedidoAjenoNoAdmin_FallaConMensajeDePermiso()
    {
        var pedido = CrearPedido(idUsuario: 99);
        pedido.DetallePedido = new List<DetallePedido>();
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoConProductoAsync(10)).ReturnsAsync(pedido);

        var resultado = await _sut.ObtenerDetallesPedidoAsync(10);

        Assert.False(resultado.IsSuccess);
        Assert.Equal("No tienes permiso para ver este pedido.", resultado.Message);
        _pedidoRepoMock.Verify(r => r.ObtenerCapturasPorPedidoAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task CancelarPedidoAsync_PedidoAjenoNoAdmin_FallaConMensajeDePermiso()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(CrearPedido(idUsuario: 99));

        var resultado = await _sut.CancelarPedidoAsync(10);

        Assert.False(resultado.IsSuccess);
        Assert.Equal("No tienes permiso para cancelar este pedido.", resultado.Message);
        _pedidoRepoMock.Verify(r => r.ActualizarPedidoAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task CancelarPedidoAsync_PedidoPropioPendiente_ActualizaYDevuelveSuccess()
    {
        var pedido = CrearPedido(idUsuario: 7, estado: "Pendiente");
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(pedido);
        _pedidoRepoMock.Setup(r => r.ActualizarPedidoAsync(pedido))
            .ReturnsAsync(OperationResult<Pedidos>.Ok(pedido));

        var resultado = await _sut.CancelarPedidoAsync(10);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoPedido.Cancelado.ToString(), pedido.EstadoPedido);
        _pedidoRepoMock.Verify(r => r.ActualizarPedidoAsync(pedido), Times.Once);
    }

    [Fact]
    public async Task CancelarPedidoAsync_PedidoAjenoAdmin_NoFallaPorPermiso()
    {
        _currentUserMock.Setup(x => x.IsAdmin()).Returns(true);
        var pedido = CrearPedido(idUsuario: 99, estado: "Pendiente");
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(pedido);
        _pedidoRepoMock.Setup(r => r.ActualizarPedidoAsync(pedido))
            .ReturnsAsync(OperationResult<Pedidos>.Ok(pedido));

        var resultado = await _sut.CancelarPedidoAsync(10);

        Assert.True(resultado.IsSuccess);
        Assert.DoesNotContain("permiso", resultado.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConfirmarEntregaAsync_PedidoAjenoNoAdmin_FallaConMensajeDePermiso()
    {
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(CrearPedido(idUsuario: 99, estado: "Enviado"));

        var resultado = await _sut.ConfirmarEntregaAsync(10);

        Assert.False(resultado.IsSuccess);
        Assert.Equal("No tienes permiso para confirmar la entrega de este pedido.", resultado.Message);
        _pedidoRepoMock.Verify(r => r.ActualizarPedidoAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmarEntregaAsync_PedidoPropioEnviado_NoFallaPorPermisoYMarcaEntregado()
    {
        var pedido = CrearPedido(idUsuario: 7, estado: "Enviado");
        _pedidoRepoMock.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(pedido);
        _pedidoRepoMock.Setup(r => r.ActualizarPedidoAsync(pedido))
            .ReturnsAsync(OperationResult<Pedidos>.Ok(pedido));

        var resultado = await _sut.ConfirmarEntregaAsync(10);

        Assert.True(resultado.IsSuccess);
        Assert.DoesNotContain("permiso", resultado.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(EstadoPedido.Entregado.ToString(), pedido.EstadoPedido);
    }
}
