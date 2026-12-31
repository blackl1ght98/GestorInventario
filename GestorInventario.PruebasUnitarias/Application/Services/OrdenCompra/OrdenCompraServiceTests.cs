using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.OrdenCompra;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.OrdenCompra;

/// <summary>
/// Tests del núcleo de órdenes de compra: numeración OC-YYYY-NNNN, totales
/// con CalculadoraFiscal (IVA 21%), validaciones de creación, reglas de
/// edición (solo en Pendiente) y cancelación (solo sin recepciones).
/// </summary>
public class OrdenCompraServiceTests
{
    private readonly Mock<IOrdenCompraRepository> _ordenes = new();
    private readonly Mock<IProductRepository> _productos = new();
    private readonly Mock<IProviderRepository> _proveedores = new();
    private readonly Mock<INotificationRepository> _notificaciones = new();
    private readonly Mock<ICurrentUserAccessor> _currentUser = new();
    private readonly Mock<ILogger<OrdenCompraService>> _logger = new();
    private readonly OrdenCompraService _sut;

    public OrdenCompraServiceTests()
    {
        _sut = new OrdenCompraService(
            _ordenes.Object, _productos.Object, _proveedores.Object,
            _notificaciones.Object, _currentUser.Object, _logger.Object);

        _currentUser.Setup(c => c.GetCurrentUserId()).Returns(7);

        // Por defecto el proveedor no tiene usuarios vinculados: crear no
        // notifica a nadie (cada test de notificacion monta su escenario).
        _ordenes.Setup(r => r.ObtenerUsuariosPorProveedorAsync(It.IsAny<int>()))
            .ReturnsAsync(new List<int>());
        _proveedores.Setup(p => p.ObtenerProveedorIdAsync(It.IsAny<int>()))
            .ReturnsAsync(new Proveedores { Id = 3, NombreProveedor = "Distri Sur" });
        _ordenes.Setup(r => r.ObtenerUltimoNumeroOrdenAsync(It.IsAny<string>()))
            .ReturnsAsync((string?)null);
    }

    // --- Ayudantes --------------------------------------------------------

    private static CrearOrdenCompraDto DtoValido() => new()
    {
        IdProveedor = 3,
        Lineas = new List<LineaOrdenCompraDto>
        {
            new() { IdProducto = 10, Cantidad = 2, CostoUnitario = 5.00m },
            new() { IdProducto = 11, Cantidad = 1, CostoUnitario = 200m }
        }
    };

    private void SetupProductosExistentes(params int[] ids) =>
        _productos.Setup(p => p.ObtenerProductosPorIdsAsync(It.IsAny<IEnumerable<int>>()))
            .ReturnsAsync(ids.Select(i => new Productos { Id = i }).ToList());

    private void SetupGuardarOrdenOk(int idAsignado = 42) =>
        _ordenes.Setup(r => r.AgregarOrdenAsync(It.IsAny<OrdenesCompra>()))
            .Returns((OrdenesCompra o) =>
            {
                o.Id = idAsignado;
                return Task.FromResult(OperationResult<OrdenesCompra>.Ok(o, "creada"));
            });

    private static OrdenesCompra OrdenPendienteConUnaLinea() => new()
    {
        Id = 42,
        NumeroOrden = $"OC-{DateTime.Now.Year}-0001",
        IdProveedor = 3,
        Estado = "Pendiente",
        FechaOrden = DateTime.Now,
        Currency = "EUR",
        Iva = 1.05m,
        Subtotal = 5.00m,
        Total = 6.05m,
        IdUsuarioCreador = 7,
        FechaCreacion = DateTime.Now,
        IdProveedorNavigation = new Proveedores { Id = 3, NombreProveedor = "Distri Sur" },
        DetalleOrdenCompra = new List<DetalleOrdenCompra>
        {
            new()
            {
                Id = 1,
                IdOrdenCompra = 42,
                IdProducto = 10,
                Cantidad = 1,
                CostoUnitario = 5.00m,
                CantidadRecibida = 0,
                Subtotal = 5.00m
            }
        }
    };

    private void SetupActualizarOrdenOk() =>
        _ordenes.Setup(r => r.ActualizarOrdenAsync(It.IsAny<OrdenesCompra>()))
            .Returns((OrdenesCompra o) => Task.FromResult(OperationResult<OrdenesCompra>.Ok(o, "actualizada")));

    // --- CrearOrdenCompraAsync --------------------------------------------

    [Fact]
    public async Task CrearOrdenCompraAsync_Valida_CreaConNumeroEstadoYTotales()
    {
        SetupProductosExistentes(10, 11);
        OrdenesCompra? capturada = null;
        _ordenes.Setup(r => r.AgregarOrdenAsync(It.IsAny<OrdenesCompra>()))
            .Callback<OrdenesCompra>(o => capturada = o)
            .Returns((OrdenesCompra o) =>
            {
                o.Id = 42;
                return Task.FromResult(OperationResult<OrdenesCompra>.Ok(o, "creada"));
            });

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.True(resultado.Success);
        Assert.Equal(42, resultado.Data!.Id);
        Assert.Equal($"OC-{DateTime.Now.Year}-0001", resultado.Data.NumeroOrden);

        Assert.NotNull(capturada);
        Assert.Equal("Pendiente", capturada!.Estado);
        Assert.Equal(7, capturada.IdUsuarioCreador);
        Assert.Equal("EUR", capturada.Currency);
        // 2*5 + 1*200 = 210 subtotal; IVA 21% = 44.10; total 254.10
        Assert.Equal(210m, capturada.Subtotal);
        Assert.Equal(44.10m, capturada.Iva);
        Assert.Equal(254.10m, capturada.Total);
        Assert.Equal(2, capturada.DetalleOrdenCompra.Count);
        Assert.All(capturada.DetalleOrdenCompra, l => Assert.Equal(0, l.CantidadRecibida));
        Assert.Equal(10m, capturada.DetalleOrdenCompra.First(l => l.IdProducto == 10).Subtotal);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_NumeroSecuencial_SumaAlUltimoDelAnio()
    {
        SetupProductosExistentes(10, 11);
        SetupGuardarOrdenOk();
        _ordenes.Setup(r => r.ObtenerUltimoNumeroOrdenAsync(It.IsAny<string>()))
            .ReturnsAsync($"OC-{DateTime.Now.Year}-0007");

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.True(resultado.Success);
        Assert.Equal($"OC-{DateTime.Now.Year}-0008", resultado.Data!.NumeroOrden);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_SinLineas_Falla()
    {
        var dto = DtoValido();
        dto.Lineas.Clear();

        var resultado = await _sut.CrearOrdenCompraAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("al menos una linea", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_CantidadNoPositiva_Falla()
    {
        var dto = DtoValido();
        dto.Lineas[0] = new LineaOrdenCompraDto { IdProducto = 10, Cantidad = 0, CostoUnitario = 5.00m };

        var resultado = await _sut.CrearOrdenCompraAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("cantidad mayor que cero", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_CostoNoPositivo_Falla()
    {
        var dto = DtoValido();
        dto.Lineas[1] = new LineaOrdenCompraDto { IdProducto = 11, Cantidad = 1, CostoUnitario = -1m };

        var resultado = await _sut.CrearOrdenCompraAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("coste unitario mayor que cero", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_LineasDuplicadas_Falla()
    {
        var dto = DtoValido();
        dto.Lineas.Add(new LineaOrdenCompraDto { IdProducto = 10, Cantidad = 1, CostoUnitario = 5m });

        var resultado = await _sut.CrearOrdenCompraAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("duplicadas", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_ProveedorInexistente_Falla()
    {
        // Task.FromResult con tipo explicito: la interfaz declara Task<Proveedores>
        // (no anulable) y default(T)/(T?)null hacian que la inferencia de Moq
        // cayera en el overload anulable -> CS8620. Aqui el tipo casa exacto.
        _proveedores.Setup(p => p.ObtenerProveedorIdAsync(It.IsAny<int>()))
            .Returns(Task.FromResult<Proveedores>(null!));

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.False(resultado.Success);
        Assert.Contains("proveedor indicado no existe", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_ProductosFaltantes_Falla()
    {
        SetupProductosExistentes(10); // falta el 11

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.False(resultado.Success);
        Assert.Contains("11", resultado.Message);
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_UsuarioNoAutenticado_Falla()
    {
        _currentUser.Setup(c => c.GetCurrentUserId()).Returns(0);

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.False(resultado.Success);
        Assert.Contains("no autenticado", resultado.Message);
    }

    // --- CancelarOrdenAsync -------------------------------------------------

    [Fact]
    public async Task CancelarOrdenAsync_Pendiente_Cancela()
    {
        var orden = OrdenPendienteConUnaLinea();
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);
        SetupActualizarOrdenOk();

        var resultado = await _sut.CancelarOrdenAsync(42);

        Assert.True(resultado.Success);
        Assert.Equal("Cancelada", orden.Estado);
    }

    [Fact]
    public async Task CancelarOrdenAsync_Recibida_Falla()
    {
        var orden = OrdenPendienteConUnaLinea();
        orden.Estado = "ParcialRecibida";
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);

        var resultado = await _sut.CancelarOrdenAsync(42);

        Assert.False(resultado.Success);
        Assert.Contains("Pendiente", resultado.Message);
        Assert.Equal("ParcialRecibida", orden.Estado);
    }

    [Fact]
    public async Task CancelarOrdenAsync_YaCancelada_Falla()
    {
        var orden = OrdenPendienteConUnaLinea();
        orden.Estado = "Cancelada";
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);

        var resultado = await _sut.CancelarOrdenAsync(42);

        Assert.False(resultado.Success);
        Assert.Contains("ya esta cancelada", resultado.Message);
    }

    // --- ObtenerOrdenDetalleAsync -------------------------------------------

    [Fact]
    public async Task ObtenerOrdenDetalleAsync_NoExiste_Falla()
    {
        _ordenes.Setup(r => r.ObtenerOrdenConDetallesAsync(99)).ReturnsAsync((OrdenesCompra?)null);

        var resultado = await _sut.ObtenerOrdenDetalleAsync(99);

        Assert.False(resultado.Success);
        Assert.Contains("no encontrada", resultado.Message);
    }

    [Fact]
    public async Task ObtenerOrdenDetalleAsync_Existe_MapeaCabeceraYNombres()
    {
        _ordenes.Setup(r => r.ObtenerOrdenConDetallesAsync(42)).ReturnsAsync(OrdenPendienteConUnaLinea());

        var resultado = await _sut.ObtenerOrdenDetalleAsync(42);

        Assert.True(resultado.Success);
        Assert.Equal("Distri Sur", resultado.Data!.NombreProveedor);
        Assert.Single(resultado.Data.Lineas);
        Assert.Equal(42, resultado.Data.Id);
    }

    // --- Portal del proveedor (modelo A) + notificaciones -----------------

    [Fact]
    public async Task CrearOrdenCompraAsync_Valida_NotificaAUsuariosVinculadosAlProveedor()
    {
        SetupProductosExistentes(10, 11);
        SetupGuardarOrdenOk();
        _ordenes.Setup(r => r.ObtenerUsuariosPorProveedorAsync(3)).ReturnsAsync(new List<int> { 9, 10 });
        var notificaciones = new List<Notificacion>();
        _notificaciones.Setup(n => n.CrearNotificacionAsync(It.IsAny<Notificacion>()))
            .Callback<Notificacion>(n => notificaciones.Add(n))
            .ReturnsAsync((Notificacion n) => OperationResult<string>.Ok("ok"));

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.True(resultado.Success);
        Assert.Equal(2, notificaciones.Count);
        Assert.Equal(new[] { 9, 10 }, notificaciones.Select(n => n.UsuarioId));
        Assert.All(notificaciones, n =>
        {
            Assert.Equal("Nueva orden de compra", n.Titulo);
            Assert.Equal("Info", n.Tipo);
            Assert.Contains("OC-", n.Mensaje);
        });
    }

    [Fact]
    public async Task CrearOrdenCompraAsync_NotificacionFalla_LaOrdenSeCreaIgual_FailOpen()
    {
        SetupProductosExistentes(10, 11);
        SetupGuardarOrdenOk();
        _ordenes.Setup(r => r.ObtenerUsuariosPorProveedorAsync(3)).ReturnsAsync(new List<int> { 9 });
        _notificaciones.Setup(n => n.CrearNotificacionAsync(It.IsAny<Notificacion>()))
            .ThrowsAsync(new Exception("notificaciones caidas"));

        var resultado = await _sut.CrearOrdenCompraAsync(DtoValido());

        Assert.True(resultado.Success);
    }

    [Fact]
    public async Task EsProveedorAsync_UsuarioNoPositivo_FalseSinConsultarRepositorio()
    {
        var resultado = await _sut.EsProveedorAsync(0);

        Assert.False(resultado);
        _ordenes.Verify(r => r.EsProveedorAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task ObtenerOrdenesPortalAsync_MapeaDtos()
    {
        _ordenes.Setup(r => r.ObtenerOrdenesParaProveedorAsync(5, null))
            .ReturnsAsync(new List<OrdenesCompra> { OrdenPendienteConUnaLinea() });

        var resultado = await _sut.ObtenerOrdenesPortalAsync(5);

        Assert.True(resultado.Success);
        Assert.Single(resultado.Data!);
        Assert.Equal("Distri Sur", resultado.Data![0].NombreProveedor);
    }

    [Fact]
    public async Task ObtenerDetallePortalAsync_OrdenDeOtroProveedor_Falla_AntiIdor()
    {
        _ordenes.Setup(r => r.ObtenerOrdenParaProveedorAsync(42, 5)).ReturnsAsync((OrdenesCompra?)null);

        var resultado = await _sut.ObtenerDetallePortalAsync(42, 5);

        Assert.False(resultado.Success);
        Assert.Contains("no pertenece", resultado.Message);
    }

    // --- Recepción (ronda 2) ------------------------------------------------

    private void SetupRecibirOk() =>
        _ordenes.Setup(r => r.RecibirOrdenAsync(It.IsAny<OrdenesCompra>(), It.IsAny<IReadOnlyDictionary<int, int>>()))
            .ReturnsAsync(OperationResult<string>.Ok("ok"));

    [Fact]
    public async Task RecibirOrdenCompraAsync_TodoPedido_PasaARecibidaConFecha()
    {
        var orden = OrdenPendienteConUnaLinea(); // linea: cantidad 1
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);
        IReadOnlyDictionary<int, int>? cantidadesCapturadas = null;
        _ordenes.Setup(r => r.RecibirOrdenAsync(It.IsAny<OrdenesCompra>(), It.IsAny<IReadOnlyDictionary<int, int>>()))
            .Callback<OrdenesCompra, IReadOnlyDictionary<int, int>>((o, c) => cantidadesCapturadas = c)
            .ReturnsAsync(OperationResult<string>.Ok("ok"));

        var resultado = await _sut.RecibirOrdenCompraAsync(42, new List<LineaRecibidaDto>
        {
            new() { IdLinea = 1, CantidadRecibida = 1 }
        });

        Assert.True(resultado.Success);
        Assert.Equal("Recibida", orden.Estado);
        Assert.NotNull(orden.FechaRecepcion);
        Assert.NotNull(cantidadesCapturadas);
        Assert.Equal(1, cantidadesCapturadas![1]);
    }

    [Fact]
    public async Task RecibirOrdenCompraAsync_Parcial_PasaAParcialRecibidaSinFecha()
    {
        var orden = OrdenPendienteConUnaLinea();
        orden.DetalleOrdenCompra.Add(new DetalleOrdenCompra
        {
            Id = 2, IdOrdenCompra = 42, IdProducto = 11,
            Cantidad = 3, CostoUnitario = 10m, CantidadRecibida = 0, Subtotal = 30m
        });
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);
        SetupRecibirOk();

        var resultado = await _sut.RecibirOrdenCompraAsync(42, new List<LineaRecibidaDto>
        {
            new() { IdLinea = 1, CantidadRecibida = 1 }, // linea 1 completa
            new() { IdLinea = 2, CantidadRecibida = 1 }  // linea 2 parcial (1 de 3)
        });

        Assert.True(resultado.Success);
        Assert.Equal("ParcialRecibida", orden.Estado);
        Assert.Null(orden.FechaRecepcion);
    }

    [Fact]
    public async Task RecibirOrdenCompraAsync_ExcedePedido_Falla()
    {
        var orden = OrdenPendienteConUnaLinea(); // cantidad 1
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);

        var resultado = await _sut.RecibirOrdenCompraAsync(42, new List<LineaRecibidaDto>
        {
            new() { IdLinea = 1, CantidadRecibida = 2 }
        });

        Assert.False(resultado.Success);
        Assert.Contains("excederia", resultado.Message);
        _ordenes.Verify(r => r.RecibirOrdenAsync(It.IsAny<OrdenesCompra>(), It.IsAny<IReadOnlyDictionary<int, int>>()), Times.Never);
    }

    [Fact]
    public async Task RecibirOrdenCompraAsync_OrdenCancelada_Falla()
    {
        var orden = OrdenPendienteConUnaLinea();
        orden.Estado = "Cancelada";
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);

        var resultado = await _sut.RecibirOrdenCompraAsync(42, new List<LineaRecibidaDto>
        {
            new() { IdLinea = 1, CantidadRecibida = 1 }
        });

        Assert.False(resultado.Success);
        Assert.Contains("cancelada", resultado.Message);
    }

    [Fact]
    public async Task RecibirOrdenCompraAsync_TodoCero_Falla()
    {
        var orden = OrdenPendienteConUnaLinea();
        _ordenes.Setup(r => r.ObtenerOrdenParaModificarAsync(42)).ReturnsAsync(orden);

        var resultado = await _sut.RecibirOrdenCompraAsync(42, new List<LineaRecibidaDto>
        {
            new() { IdLinea = 1, CantidadRecibida = 0 }
        });

        Assert.False(resultado.Success);
        Assert.Contains("mayor que cero", resultado.Message);
    }

    [Fact]
    public async Task ObtenerOrdenesCompraAsync_MapeaLista()
    {
        _ordenes.Setup(r => r.ObtenerOrdenesAsync(It.IsAny<int?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<OrdenesCompra> { OrdenPendienteConUnaLinea() });

        var resultado = await _sut.ObtenerOrdenesCompraAsync();

        Assert.True(resultado.Success);
        Assert.Single(resultado.Data!);
        Assert.Single(resultado.Data![0].Lineas);
    }
}
