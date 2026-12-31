using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.OrdenCompraRepository;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Repositories;

/// <summary>
/// Recepción atómica a nivel de datos: el stock (Productos.Cantidad), el
/// coste medio ponderado (CostoPromedio) y la CantidadRecibida de las
/// lineas se actualizan en la misma transaccion. InMemory con grafo
/// completo (producto sembrado — leccion del test anterior).
/// </summary>
public class OrdenCompraRepositoryRecibirTests : IDisposable
{
    private readonly GestorInventarioContext _context;
    private readonly OrdenCompraRepository _sut;

    public OrdenCompraRepositoryRecibirTests()
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new GestorInventarioContext(options);
        _sut = new OrdenCompraRepository(_context);

        _context.Proveedores.Add(new Proveedores
        {
            Id = 1, NombreProveedor = "Distri Sur", Contacto = "c", Direccion = "d", IdUsuario = 1
        });
        _context.Productos.AddRange(
            new Productos
            {
                Id = 10, NombreProducto = "Con stock", Descripcion = "d", Imagen = "i",
                CodigoBarras = "cb", CodigoBarrasImagen = "cbi", Cantidad = 5, Precio = 9m,
                IdProveedor = 1, CostoPromedio = 2m,
                FechaCreacion = DateTime.Now, FechaModificacion = DateTime.Now
            },
            new Productos
            {
                Id = 11, NombreProducto = "Sin stock", Descripcion = "d", Imagen = "i",
                CodigoBarras = "cb2", CodigoBarrasImagen = "cbi2", Cantidad = 0, Precio = 9m,
                IdProveedor = 1, CostoPromedio = 0m,
                FechaCreacion = DateTime.Now, FechaModificacion = DateTime.Now
            });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private OrdenesCompra SembrarOrdenConLineas(params (int idLinea, int idProducto, int cantidad, decimal costo)[] lineas)
    {
        var orden = new OrdenesCompra
        {
            Id = 1,
            NumeroOrden = "OC-2026-0001",
            IdProveedor = 1,
            Estado = "Pendiente",
            FechaOrden = DateTime.Now,
            Currency = "EUR",
            IdUsuarioCreador = 7,
            FechaCreacion = DateTime.Now,
            DetalleOrdenCompra = lineas.Select(l => new DetalleOrdenCompra
            {
                IdProducto = l.idProducto,
                Cantidad = l.cantidad,
                CostoUnitario = l.costo,
                CantidadRecibida = 0,
                Subtotal = l.cantidad * l.costo
            }).ToList()
        };

        _context.OrdenesCompra.Add(orden);
        _context.SaveChanges();
        return orden;
    }

    [Fact]
    public async Task RecibirOrdenAsync_ActualizaStockYCostePonderado()
    {
        SembrarOrdenConLineas((1, 10, 5, 4m)); // stock 5 @ coste 2; llegan 5 @ coste 4
        var orden = await _sut.ObtenerOrdenParaModificarAsync(1);

        var resultado = await _sut.RecibirOrdenAsync(orden!, new Dictionary<int, int> { [1] = 5 });

        Assert.True(resultado.Success);
        var producto = await _context.Productos.FindAsync(10);
        Assert.Equal(10, producto!.Cantidad);        // 5 previos + 5 recibidos
        Assert.Equal(3.00m, producto.CostoPromedio); // (5*2 + 5*4) / 10 = 3

        var linea = await _context.DetalleOrdenCompra.FirstAsync(d => d.IdOrdenCompra == 1);
        Assert.Equal(5, linea.CantidadRecibida);
    }

    [Fact]
    public async Task RecibirOrdenAsync_SinStockPrevio_CosteIgualALaCompra()
    {
        SembrarOrdenConLineas((1, 11, 2, 7.5m)); // stock 0, coste 0
        var orden = await _sut.ObtenerOrdenParaModificarAsync(1);

        var resultado = await _sut.RecibirOrdenAsync(orden!, new Dictionary<int, int> { [1] = 2 });

        Assert.True(resultado.Success);
        var producto = await _context.Productos.FindAsync(11);
        Assert.Equal(2, producto!.Cantidad);
        Assert.Equal(7.50m, producto.CostoPromedio);
    }

    [Fact]
    public async Task RecibirOrdenAsync_SoloActualizaLineasConRecibidaMayorACero()
    {
        SembrarOrdenConLineas((1, 10, 2, 5m), (2, 11, 3, 4m));
        var orden = await _sut.ObtenerOrdenParaModificarAsync(1);

        var resultado = await _sut.RecibirOrdenAsync(
            orden!, new Dictionary<int, int> { [1] = 2, [2] = 0 });

        Assert.True(resultado.Success);
        var producto10 = await _context.Productos.FindAsync(10);
        var producto11 = await _context.Productos.FindAsync(11);
        Assert.Equal(7, producto10!.Cantidad); // 5 + 2
        Assert.Equal(0, producto11!.Cantidad); // la linea con 0 no toca nada
    }

    [Fact]
    public async Task RecibirOrdenAsync_PersisteEstadoYFechaDeLaOrden()
    {
        SembrarOrdenConLineas((1, 10, 1, 3m));
        var orden = await _sut.ObtenerOrdenParaModificarAsync(1);
        orden!.Estado = "Recibida"; // el servicio lo fija antes de llamar
        orden.FechaRecepcion = DateTime.Now;

        var resultado = await _sut.RecibirOrdenAsync(orden, new Dictionary<int, int> { [1] = 1 });

        Assert.True(resultado.Success);
        var guardada = await _context.OrdenesCompra.FirstAsync(o => o.Id == 1);
        Assert.Equal("Recibida", guardada.Estado);
        Assert.NotNull(guardada.FechaRecepcion);
    }
}
