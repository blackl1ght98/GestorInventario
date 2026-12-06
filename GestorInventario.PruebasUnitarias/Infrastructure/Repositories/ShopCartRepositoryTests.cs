using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.ShopCartRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Repositories;

public class ShopCartRepositoryTests
{
    private static GestorInventarioContext CrearContexto(string nombreDb)
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(nombreDb)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        return new GestorInventarioContext(options);
    }

    private static ShopCartRepository CrearSut(GestorInventarioContext context)
        => new(context, Mock.Of<ILogger<ShopCartRepository>>());

    private static Pedidos Carrito(int id, DateTime fechaPedido, bool esCarrito = true) => new()
    {
        Id = id,
        NumeroPedido = $"PED-{id}",
        FechaPedido = fechaPedido,
        EstadoPedido = esCarrito ? "Carrito" : "Pendiente",
        IdUsuario = 1,
        Subtotal = 0,
        Iva = 0,
        Total = 0,
        Currency = "EUR",
        EsCarrito = esCarrito
    };

    [Fact]
    public async Task ObtenerCarritosAbandonadosAsync_SoloDevuelveLosMasAntiguosQueElCutoff()
    {
        await using var context = CrearContexto(Guid.NewGuid().ToString());

        var cutoff = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

        context.Pedidos.AddRange(
            Carrito(1, cutoff.AddSeconds(-1)), // más antiguo -> sí
            Carrito(2, cutoff.AddSeconds(1))); // más reciente -> no
        await context.SaveChangesAsync();

        var sut = CrearSut(context);

        var resultado = await sut.ObtenerCarritosAbandonadosAsync(cutoff);

        Assert.Single(resultado);
        Assert.Equal(1, resultado[0].Id);
    }

    [Fact]
    public async Task ObtenerCarritosAbandonadosAsync_ElCarritoJustoEnElCutoff_NoSeConsideraAbandonado()
    {
        // El filtro es estricto (`FechaPedido < cutoff`): el instante exacto
        // del corte todavía no cuenta como abandonado.
        await using var context = CrearContexto(Guid.NewGuid().ToString());

        var cutoff = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

        context.Pedidos.AddRange(
            Carrito(1, cutoff),                  // justo en el límite -> no
            Carrito(2, cutoff.AddMilliseconds(-1))); // un instante antes -> sí
        await context.SaveChangesAsync();

        var sut = CrearSut(context);

        var resultado = await sut.ObtenerCarritosAbandonadosAsync(cutoff);

        Assert.Single(resultado);
        Assert.Equal(2, resultado[0].Id);
    }

    [Fact]
    public async Task ObtenerCarritosAbandonadosAsync_NoDevuelvePedidosQueYaNoSonCarrito()
    {
        // La otra condición de la barrera: aunque sea antiguo, si EsCarrito es
        // false (ya se convirtió en pedido) no se devuelve.
        await using var context = CrearContexto(Guid.NewGuid().ToString());

        var cutoff = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

        context.Pedidos.AddRange(
            Carrito(1, cutoff.AddDays(-2), esCarrito: false),
            Carrito(2, cutoff.AddDays(-2), esCarrito: true));
        await context.SaveChangesAsync();

        var sut = CrearSut(context);

        var resultado = await sut.ObtenerCarritosAbandonadosAsync(cutoff);

        Assert.Single(resultado);
        Assert.Equal(2, resultado[0].Id);
    }
}
