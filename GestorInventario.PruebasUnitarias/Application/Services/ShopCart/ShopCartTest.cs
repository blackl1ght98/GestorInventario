using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Carrito;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.ShopCart;

public class ShopCartTest
{
    private readonly Mock<ICarritoRepository> _mockCarrito = new();
    private readonly Mock<ICurrentUserAccessor> _mockUserAccessor = new();
    private readonly Mock<ILogger<CarritoService>> _mockLogger = new();
    private readonly Mock<IPedidoService> _mockOrder = new();
    private readonly Mock<IPedidoRepository> _mockPedido = new();
    private readonly Mock<IProductRepository> _mockProducto = new();
    private readonly CarritoService _sut;

    public ShopCartTest()
    {
        _sut = new CarritoService(
            _mockCarrito.Object,
            _mockOrder.Object,
            _mockProducto.Object,
            _mockUserAccessor.Object,
            _mockLogger.Object,
            _mockPedido.Object);
    }

    private static Pedidos Carrito(int id = 10, int userId = 1) => new()
    {
        Id = id,
        IdUsuario = userId,
        EstadoPedido = "Carrito",
        EsCarrito = true,
        Currency = "EUR"
    };

    // -------------------------------------------------- EliminarCarritoActivoAsync

    [Fact]
    public async Task EliminarCarritoActivoAsync_CarritoVacio_EliminaYLoguea()
    {
        var carrito = Carrito();
        _mockUserAccessor.Setup(u => u.GetCurrentUserId()).Returns(1);
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync(carrito);
        _mockCarrito.Setup(c => c.ObtenerItemsDelCarritoAsync(10))
            .ReturnsAsync(new List<DetallePedido>());
        _mockOrder.Setup(o => o.EliminarPedidoAsync(10)).ReturnsAsync(OperationResult<string>.Ok());

        await _sut.EliminarCarritoActivoAsync();

        _mockOrder.Verify(o => o.EliminarPedidoAsync(10), Times.Once);
        _mockLogger.Verify(x => x.Log(
            LogLevel.Information,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("Carrito activo vacío eliminado")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task EliminarCarritoActivoAsync_UsuarioNoAutenticado_LogueaWarningYNoTocaRepo()
    {
        _mockUserAccessor.Setup(u => u.GetCurrentUserId()).Returns(0);

        await _sut.EliminarCarritoActivoAsync();

        _mockCarrito.Verify(c => c.ObtenerCarritoUsuarioAsync(It.IsAny<int>()), Times.Never);
        _mockLogger.Verify(x => x.Log(
            LogLevel.Warning,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("sin usuario autenticado")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task EliminarCarritoActivoAsync_SinCarrito_LogueaDebugYNoElimina()
    {
        _mockUserAccessor.Setup(u => u.GetCurrentUserId()).Returns(1);
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync((Pedidos)null!);

        await _sut.EliminarCarritoActivoAsync();

        _mockCarrito.Verify(c => c.ObtenerItemsDelCarritoAsync(It.IsAny<int>()), Times.Never);
        _mockOrder.Verify(o => o.EliminarPedidoAsync(It.IsAny<int>()), Times.Never);
        _mockLogger.Verify(x => x.Log(
            LogLevel.Debug,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("No se encontró carrito activo")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task EliminarCarritoActivoAsync_CarritoConItems_NoEliminaYLogueaInfo()
    {
        _mockUserAccessor.Setup(u => u.GetCurrentUserId()).Returns(1);
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync(Carrito());
        _mockCarrito.Setup(c => c.ObtenerItemsDelCarritoAsync(10))
            .ReturnsAsync(new List<DetallePedido> { new() { Id = 1, Cantidad = 2 } });

        await _sut.EliminarCarritoActivoAsync();

        _mockOrder.Verify(o => o.EliminarPedidoAsync(It.IsAny<int>()), Times.Never);
        _mockLogger.Verify(x => x.Log(
            LogLevel.Information,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("tiene productos")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task EliminarCarritoActivoAsync_ExcepcionEnRepo_LogueaErrorYNoRompe()
    {
        _mockUserAccessor.Setup(u => u.GetCurrentUserId()).Returns(1);
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1))
            .ThrowsAsync(new Exception("Timeout en base de datos"));

        await _sut.EliminarCarritoActivoAsync();

        _mockLogger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("Error al intentar eliminar")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    // ---------------------------------------------------------- ObtenerOCrearCarritoUsuarioAsync

    [Fact]
    public async Task CrearCarritoUsuario_CarritoExistente_DevuelveOkSinCrearNuevo()
    {
        var carrito = Carrito();
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync(carrito);

        var resultado = await _sut.ObtenerOCrearCarritoUsuarioAsync(1);

        Assert.True(resultado.Success);
        Assert.Equal(10, resultado.Data);
        _mockPedido.Verify(p => p.AgregarPedidoAsync(It.IsAny<Pedidos>()), Times.Never);
    }

    [Fact]
    public async Task CrearCarritoUsuario_SinCarrito_CreaNuevoYDevuelveOk()
    {
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(2)).ReturnsAsync((Pedidos)null!);
        _mockPedido.Setup(p => p.AgregarPedidoAsync(It.IsAny<Pedidos>()))
            .ReturnsAsync(OperationResult<Pedidos>.Ok("Guardado"));

        var resultado = await _sut.ObtenerOCrearCarritoUsuarioAsync(2);

        Assert.True(resultado.Success);
        _mockPedido.Verify(p => p.AgregarPedidoAsync(It.Is<Pedidos>(ped =>
            ped.IdUsuario == 2 && ped.EsCarrito &&
            ped.EstadoPedido == "Carrito" && ped.Currency == "EUR")), Times.Once);
    }

    [Fact]
    public async Task CrearCarritoUsuario_ExcepcionEnRepo_LogueaErrorYDevuelveFail()
    {
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(3))
            .ThrowsAsync(new Exception("BD caída"));

        var resultado = await _sut.ObtenerOCrearCarritoUsuarioAsync(3);

        Assert.False(resultado.Success);
        Assert.Equal("Error al crear el carrito", resultado.Message);
        _mockLogger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("Ocurrio un error inesperado")),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    // ------------------------------------------------------------------- IncrementarCantidadAsync

    [Fact]
    public async Task Incremento_ItemExiste_ConStock_IncrementaCantidadYReduceStock()
    {
        var detalle = new DetallePedido { Id = 1, ProductoId = 5, Cantidad = 2 };
        var producto = new Productos { Id = 5, Cantidad = 10 };
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(1, It.IsAny<int>())).ReturnsAsync(detalle);
        _mockPedido.Setup(p => p.ActualizarDetallePedidoAsync(detalle))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.IncrementarCantidadAsync(1);

        Assert.True(resultado.Success);
        Assert.Equal("IncrementarCantidadAsync realizado con exito", resultado.Message);
        Assert.Equal(3, detalle.Cantidad);
        Assert.Equal(9, producto.Cantidad);
    }

    [Fact]
    public async Task Incremento_ProductoSinStock_DevuelveFail()
    {
        var detalle = new DetallePedido { Id = 1, ProductoId = 5, Cantidad = 2 };
        var producto = new Productos { Id = 5, Cantidad = 0 };
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(1, It.IsAny<int>())).ReturnsAsync(detalle);
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);

        var resultado = await _sut.IncrementarCantidadAsync(1);

        Assert.False(resultado.Success);
        Assert.Contains("Inventario insuficiente", resultado.Message);
        _mockProducto.Verify(p => p.ActualizarProductoAsync(It.IsAny<Productos>()), Times.Never);
    }

    // ------------------------------------------------------------------ DecrementarCantidadAsync

    [Fact]
    public async Task Decremento_CantidadMayorA1_DecrementaYDevuelveStock()
    {
        var detalle = new DetallePedido { Id = 1, ProductoId = 5, Cantidad = 3 };
        var producto = new Productos { Id = 5, Cantidad = 10 };
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(1, It.IsAny<int>())).ReturnsAsync(detalle);
        _mockPedido.Setup(p => p.ActualizarDetallePedidoAsync(detalle))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.DecrementarCantidadAsync(1);

        Assert.True(resultado.Success);
        Assert.Equal(2, detalle.Cantidad);
        Assert.Equal(11, producto.Cantidad);
        _mockPedido.Verify(p => p.EliminarDetallePedidoAsync(It.IsAny<DetallePedido>()), Times.Never);
    }

    [Fact]
    public async Task Decremento_CantidadLlegaA0_EliminaDetalle()
    {
        var detalle = new DetallePedido { Id = 1, ProductoId = 5, Cantidad = 1 };
        var producto = new Productos { Id = 5, Cantidad = 10 };
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(1, It.IsAny<int>())).ReturnsAsync(detalle);
        _mockPedido.Setup(p => p.EliminarDetallePedidoAsync(detalle))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.DecrementarCantidadAsync(1);

        Assert.True(resultado.Success);
        Assert.Equal(11, producto.Cantidad);
        _mockPedido.Verify(p => p.EliminarDetallePedidoAsync(detalle), Times.Once);
    }

    // -------------------------------------------------------- AgregarProductoAlCarritoAsync

    [Fact]
    public async Task AgregarProductoAlCarrito_CantidadInvalida_DevuelveFail()
    {
        var dto = new AddProductShopCartDto { IdProducto = 1, Cantidad = 0, UsuarioId = 1 };
        var resultado = await _sut.AgregarProductoAlCarritoAsync(dto);

        Assert.False(resultado.Success);
        Assert.Equal("La cantidad debe ser mayor a cero.", resultado.Message);
    }

    [Fact]
    public async Task AgregarProductoAlCarrito_ProductoSinStock_DevuelveFail()
    {
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(1))
            .ReturnsAsync(new Productos { Id = 1, Cantidad = 2 });

        var dto = new AddProductShopCartDto { IdProducto = 1, Cantidad = 5, UsuarioId = 1 };
        var resultado = await _sut.AgregarProductoAlCarritoAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("No hay suficientes productos en stock", resultado.Message);
    }

    [Fact]
    public async Task AgregarProductoAlCarrito_ProductoNuevo_AgregaDetalleYReduceStock()
    {
        var carrito = Carrito();
        var producto = new Productos { Id = 5, Cantidad = 10 };
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync(carrito);
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ObtenerDetallesCarritoAsync(10, 5)).ReturnsAsync((DetallePedido)null!);
        _mockPedido.Setup(p => p.AgregarDetallePedidoAsync(It.IsAny<DetallePedido>()))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var dto = new AddProductShopCartDto { IdProducto = 5, Cantidad = 2, UsuarioId = 1 };
        var resultado = await _sut.AgregarProductoAlCarritoAsync(dto);

        Assert.True(resultado.Success);
        Assert.Equal("Producto agregado con exito", resultado.Message);
        Assert.Equal(8, producto.Cantidad);
        _mockPedido.Verify(p => p.AgregarDetallePedidoAsync(It.Is<DetallePedido>(d =>
            d.PedidoId == 10 && d.ProductoId == 5 && d.Cantidad == 2)), Times.Once);
    }

    [Fact]
    public async Task AgregarProductoAlCarrito_ProductoExistente_SumaCantidadYReduceStock()
    {
        var carrito = Carrito();
        var producto = new Productos { Id = 5, Cantidad = 10 };
        var detalle = new DetallePedido { Id = 1, PedidoId = 10, ProductoId = 5, Cantidad = 2 };
        _mockCarrito.Setup(c => c.ObtenerCarritoUsuarioAsync(1)).ReturnsAsync(carrito);
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ObtenerDetallesCarritoAsync(10, 5)).ReturnsAsync(detalle);
        _mockPedido.Setup(p => p.ActualizarDetallePedidoAsync(detalle))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var dto = new AddProductShopCartDto { IdProducto = 5, Cantidad = 3, UsuarioId = 1 };
        var resultado = await _sut.AgregarProductoAlCarritoAsync(dto);

        Assert.True(resultado.Success);
        Assert.Equal(5, detalle.Cantidad);
        Assert.Equal(7, producto.Cantidad);
        _mockPedido.Verify(p => p.AgregarDetallePedidoAsync(It.IsAny<DetallePedido>()), Times.Never);
        _mockPedido.Verify(p => p.ActualizarDetallePedidoAsync(detalle), Times.Once);
    }

    // ------------------------------------------------------------ EliminarProductoCarritoAsync

    [Fact]
    public async Task EliminarProductoCarrito_DetalleNoExiste_DevuelveFail()
    {
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(99, It.IsAny<int>()))
            .ReturnsAsync((DetallePedido?)null);

        var resultado = await _sut.EliminarProductoCarritoAsync(99);

        Assert.False(resultado.Success);
        _mockPedido.Verify(
            p => p.EliminarDetallePedidoAsync(It.IsAny<DetallePedido>()), Times.Never);
    }

    [Fact]
    public async Task EliminarProductoCarrito_DetalleExiste_DevuelveStockYElimina()
    {
        var detalle = new DetallePedido { Id = 1, ProductoId = 5, Cantidad = 3 };
        var producto = new Productos { Id = 5, Cantidad = 10 };
        _mockCarrito.Setup(c => c.ObtenerItemDelCarritoAsync(1, It.IsAny<int>())).ReturnsAsync(detalle);
        _mockProducto.Setup(p => p.ObtenerProductoPorIdAsync(5)).ReturnsAsync(producto);
        _mockProducto.Setup(p => p.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());
        _mockPedido.Setup(p => p.EliminarDetallePedidoAsync(detalle))
            .ReturnsAsync(OperationResult<DetallePedido>.Ok());

        var resultado = await _sut.EliminarProductoCarritoAsync(1);

        Assert.True(resultado.Success);
        Assert.Equal("Eliminacion exitosa del producto", resultado.Message);
        Assert.Equal(13, producto.Cantidad);
        _mockPedido.Verify(p => p.EliminarDetallePedidoAsync(detalle), Times.Once);
    }
}
