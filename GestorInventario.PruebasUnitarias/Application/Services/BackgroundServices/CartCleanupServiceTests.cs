using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Services.BackgroundServices;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.BackgroundServices;

public class CartCleanupServiceTests
{
    private readonly Mock<ICarritoRepository> _mockCarrito = new();
  
    private readonly Mock<IPedidoService> _mockOrderService = new();
    private readonly Mock<ILogger<CartCleanupService>> _mockLogger = new();
    private readonly CartCleanupService _sut;

    public CartCleanupServiceTests()
    {
        _sut = new CartCleanupService(
            _mockCarrito.Object,
            _mockOrderService.Object,
            _mockLogger.Object);
    }

    private static Pedidos Carrito(int id) => new()
    {
        Id = id,
        NumeroPedido = $"PED-{id}",
        FechaPedido = DateTime.UtcNow.AddDays(-2),
        EstadoPedido = "Carrito",
        IdUsuario = 1,
        Currency = "EUR",
        EsCarrito = true
    };

    [Fact]
    public async Task CleanupAbandonedCartsAsync_UsaUnCutoffDe24Horas()
    {
        // Primera barrera: el servicio solo pide carritos con más de un día
        // de antigüedad. Ejecutarlo cada segundo no adelanta esa decisión.
        DateTime cutoffCapturado = default;
        var antes = DateTime.UtcNow.AddDays(-1);

        _mockCarrito
            .Setup(c => c.ObtenerCarritosAbandonadosAsync(It.IsAny<DateTime>()))
            .Callback<DateTime>(fecha => cutoffCapturado = fecha)
            .ReturnsAsync(new List<Pedidos>());

        await _sut.CleanupAbandonedCartsAsync(CancellationToken.None);

        var despues = DateTime.UtcNow.AddDays(-1);
        Assert.InRange(cutoffCapturado, antes.AddSeconds(-1), despues.AddSeconds(1));
    }

    [Fact]
    public async Task CleanupAbandonedCartsAsync_CarritoReciente_NoSeProcesa()
    {
        // Segunda barrera: si el repositorio no lo devuelve por ser reciente,
        // el servicio no intenta borrarlo ni toca el stock.
        _mockCarrito
            .Setup(c => c.ObtenerCarritosAbandonadosAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Pedidos>());

        var resultado = await _sut.CleanupAbandonedCartsAsync(CancellationToken.None);

        Assert.Equal(0, resultado);
        _mockOrderService.Verify(o => o.EliminarPedidoAsync(It.IsAny<int>()), Times.Never);
       
    }

    [Fact]
    public async Task CleanupAbandonedCartsAsync_CarritoEliminado_SeCuentaComoRecuperado()
    {
        var carrito = Carrito(60);

        _mockCarrito
            .Setup(c => c.ObtenerCarritosAbandonadosAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Pedidos> { carrito });
        _mockOrderService
            .Setup(o => o.EliminarPedidoAsync(60))
            .ReturnsAsync(OperationResult<string>.Ok("Carrito eliminado"));

        var resultado = await _sut.CleanupAbandonedCartsAsync(CancellationToken.None);

        Assert.Equal(1, resultado);
        _mockOrderService.Verify(o => o.EliminarPedidoAsync(60), Times.Once);
    }

    [Fact]
    public async Task CleanupAbandonedCartsAsync_EliminarPedidoFalla_NoSeCuentaYNoTocaNada()
    {
        // Si EliminarPedidoAsync devuelve Fail, la limpieza no debe contar el
        // carrito ni tocar stock por su cuenta.
        var carrito = Carrito(70);

        _mockCarrito
            .Setup(c => c.ObtenerCarritosAbandonadosAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Pedidos> { carrito });
        _mockOrderService
            .Setup(o => o.EliminarPedidoAsync(70))
            .ReturnsAsync(OperationResult<string>.Fail("No se puede eliminar un pedido con historial"));

        var resultado = await _sut.CleanupAbandonedCartsAsync(CancellationToken.None);

        Assert.Equal(0, resultado);
        _mockOrderService.Verify(o => o.EliminarPedidoAsync(70), Times.Once);
    }

    [Fact]
    public async Task CleanupAbandonedCartsAsync_ErrorEnUnCarrito_NoDetieneElResto()
    {
        var carrito1 = Carrito(80);
        var carrito2 = Carrito(81);

        _mockCarrito
            .Setup(c => c.ObtenerCarritosAbandonadosAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Pedidos> { carrito1, carrito2 });
        _mockOrderService
            .Setup(o => o.EliminarPedidoAsync(80))
            .ThrowsAsync(new InvalidOperationException("fallo simulado"));
        _mockOrderService
            .Setup(o => o.EliminarPedidoAsync(81))
            .ReturnsAsync(OperationResult<string>.Ok("Carrito eliminado"));

        var resultado = await _sut.CleanupAbandonedCartsAsync(CancellationToken.None);

        Assert.Equal(1, resultado);
        _mockOrderService.Verify(o => o.EliminarPedidoAsync(80), Times.Once);
        _mockOrderService.Verify(o => o.EliminarPedidoAsync(81), Times.Once);
    }
}
