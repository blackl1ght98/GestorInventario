using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.OrdenCompraRepository;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Repositories;

/// <summary>
/// Proteccion anti-IDOR del portal del proveedor A NIVEL DE CONSULTA: el
/// filtro por usuario de sesion vive en el WHERE del repositorio, no en
/// quien llama. Contexto InMemory real (mismo enfoque que
/// IntentoAccesoServiceTests): usuario 1 -> proveedor 1; usuario 2 ->
/// proveedor 2; una orden del proveedor 1.
/// </summary>
public class OrdenCompraRepositoryPortalTests : IDisposable
{
    private readonly GestorInventarioContext _context;
    private readonly OrdenCompraRepository _sut;

    public OrdenCompraRepositoryPortalTests()
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new GestorInventarioContext(options);
        _sut = new OrdenCompraRepository(_context);

        _context.Proveedores.AddRange(
            new Proveedores { Id = 1, NombreProveedor = "Distri Sur", Contacto = "c", Direccion = "d", IdUsuario = 1 },
            new Proveedores { Id = 2, NombreProveedor = "Otro Proveedor", Contacto = "c", Direccion = "d", IdUsuario = 2 });

        // Grafo completo: el producto de la linea debe existir — sin el,
        // InMemory no materializaba la cadena ThenInclude y la coleccion
        // de lineas salia vacia (observado en la primera ejecucion).
        _context.Productos.Add(new Productos
        {
            Id = 10, NombreProducto = "Producto prueba", Descripcion = "d", Imagen = "i",
            CodigoBarras = "cb", CodigoBarrasImagen = "cbi", Cantidad = 5, Precio = 1m,
            IdProveedor = 1, FechaCreacion = DateTime.Now, FechaModificacion = DateTime.Now
        });

        _context.OrdenesCompra.Add(new OrdenesCompra
        {
            Id = 1,
            NumeroOrden = "OC-2026-0001",
            IdProveedor = 1,
            Estado = "Pendiente",
            FechaOrden = DateTime.Now,
            Currency = "EUR",
            IdUsuarioCreador = 7,
            FechaCreacion = DateTime.Now,
            // Linea sin claves explicitas: EF genera la clave y fija la FK
            // via navegacion (mas fiable que los Ids explicitos en InMemory).
            DetalleOrdenCompra = new List<DetalleOrdenCompra>
            {
                new()
                {
                    IdProducto = 10,
                    Cantidad = 2, CostoUnitario = 5m, CantidadRecibida = 0, Subtotal = 10m
                }
            }
        });

        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task ObtenerOrdenParaProveedorAsync_Dueno_LaEncuentraConLineas()
    {
        var orden = await _sut.ObtenerOrdenParaProveedorAsync(1, 1);

        Assert.NotNull(orden);
        Assert.Equal("OC-2026-0001", orden!.NumeroOrden);
        Assert.Single(orden.DetalleOrdenCompra);
    }

    [Fact]
    public async Task ObtenerOrdenParaProveedorAsync_OtroUsuario_Null_AntiIdor()
    {
        var orden = await _sut.ObtenerOrdenParaProveedorAsync(1, 2);

        Assert.Null(orden);
    }

    [Fact]
    public async Task ObtenerOrdenesParaProveedorAsync_SoloSusOrdenes()
    {
        var propias = await _sut.ObtenerOrdenesParaProveedorAsync(1);
        var ajenas = await _sut.ObtenerOrdenesParaProveedorAsync(2);

        Assert.Single(propias);
        Assert.Empty(ajenas);
    }

    [Fact]
    public async Task ObtenerOrdenesParaProveedorAsync_FiltroEstado()
    {
        Assert.Single(await _sut.ObtenerOrdenesParaProveedorAsync(1, "Pendiente"));
        Assert.Empty(await _sut.ObtenerOrdenesParaProveedorAsync(1, "Recibida"));
    }

    [Fact]
    public async Task EsProveedorAsync_SoloParaVinculados()
    {
        Assert.True(await _sut.EsProveedorAsync(1));
        Assert.True(await _sut.EsProveedorAsync(2));
        Assert.False(await _sut.EsProveedorAsync(99));
    }

    [Fact]
    public async Task ObtenerUsuariosPorProveedorAsync_Vinculados()
    {
        var usuarios = await _sut.ObtenerUsuariosPorProveedorAsync(1);

        Assert.Equal(new[] { 1 }, usuarios);
    }
}
