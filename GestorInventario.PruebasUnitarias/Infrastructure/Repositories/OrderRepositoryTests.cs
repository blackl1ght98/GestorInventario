using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.OrderRepository;
using GestorInventario.Infrastructure.Repositories.ProductRepository;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Repositories;

public class OrderRepositoryTests
{
    private static GestorInventarioContext CrearContexto(string nombreDb)
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(nombreDb)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        return new GestorInventarioContext(options);
    }

    [Fact]
    public async Task ObtenerPedidoPorIdAsync_CargaSoloElPedidoYResuelveElRestoAparte()
    {
        await using var context = CrearContexto(Guid.NewGuid().ToString());

        var usuario = new Usuarios
        {
            Id = 1,
            Email = "cliente@test.com",
            NombreCompleto = "Cliente Test",
            Password = "hash",
            Salt = new byte[] { 1, 2, 3 },
            Telefono = "600000000",
            Direccion = "Calle 1",
            CodigoPostal = "28001",
            Ciudad = "Madrid"
        };
        var producto = new Productos
        {
            Id = 10,
            NombreProducto = "Producto",
            Descripcion = "Descripcion",
            Imagen = "img",
            Precio = 25m,
            Cantidad = 5,
            IdProveedor = 1,
            CodigoBarras = "123",
            CodigoBarrasImagen = "img"
        };
        var pedido = new Pedidos
        {
            Id = 1,
            IdUsuario = 1,
            NumeroPedido = "PED-1",
            FechaPedido = DateTime.UtcNow,
            EstadoPedido = "Pagado",
            Currency = "EUR",
            EsCarrito = false
        };
        var detalle = new DetallePedido
        {
            Id = 1,
            PedidoId = 1,
            ProductoId = 10,
            Cantidad = 2
        };
        var capture = new PayPalPaymentCaptures
        {
            Id = 1,
            PedidoId = 1,
            PaymentId = "pay-1",
            CaptureId = "cap-1",
            StatusCapture = "COMPLETED",
            Currency = "EUR",
            ProtectionEligibility = "ELIGIBLE",
            TransactionFeeCurrency = "EUR",
            ReceivableCurrency = "EUR",
            DisputeCategories = "NONE"
        };

        context.AddRange(usuario, producto, pedido, detalle, capture);
        await context.SaveChangesAsync();

        var sut = new OrderRepository(context);

        var resultado = await sut.ObtenerPedidoPorIdAsync(1);

        Assert.NotNull(resultado);
        // Usuario, capturas, productos y detalles ya no se cargan aquí:
        // se resuelven aparte en los callers.
        Assert.Null(resultado!.IdUsuarioNavigation);
        Assert.Empty(resultado.PayPalPaymentCaptures);
        Assert.Empty(resultado.DetallePedido);

        var detalles = await sut.ObtenerDetallesPorPedidoAsync(1);
        Assert.Single(detalles);

        var capturas = await sut.ObtenerCapturasPorPedidoAsync(1);
        Assert.Single(capturas);
        Assert.Equal("cap-1", capturas.First().CaptureId);

        var productos = await new ProductRepository(context)
            .ObtenerProductosPorIdsAsync(new[] { 10, 999 });
        Assert.Single(productos);
        Assert.Equal(25m, productos[0].Precio);
    }

    [Fact]
    public async Task ObtenerPedidoPorIdAsync_IdInexistente_DevuelveNull()
    {
        await using var context = CrearContexto(Guid.NewGuid().ToString());
        var sut = new OrderRepository(context);

        Assert.Null(await sut.ObtenerPedidoPorIdAsync(999));
    }
}
