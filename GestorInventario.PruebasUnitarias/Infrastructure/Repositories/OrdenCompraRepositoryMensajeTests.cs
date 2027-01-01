using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.OrdenCompraRepository;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Repositories;

/// <summary>
/// Ronda 3 a nivel de datos: query anti-IDOR para responder y hilo de
/// mensajes (InMemory real, mismo enfoque que los tests de portal: el
/// filtro por usuario vive en el WHERE, no en quien llama).
/// </summary>
public class OrdenCompraRepositoryMensajeTests : IDisposable
{
    private readonly GestorInventarioContext _context;
    private readonly OrdenCompraRepository _sut;

    public OrdenCompraRepositoryMensajeTests()
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new GestorInventarioContext(options);
        _sut = new OrdenCompraRepository(_context);

        _context.Usuarios.Add(new Usuarios
        {
            Id = 1, Email = "prov@test.com", Password = "p", Salt = new byte[] { 1 },
            IdRol = 1, NombreCompleto = "Usuario Proveedor", FechaNacimiento = DateTime.Now,
            Telefono = "t", Direccion = "d", FechaRegistro = DateTime.Now,
            CodigoPostal = "cp", Ciudad = "ciudad"
        });
        _context.Proveedores.Add(new Proveedores
        {
            Id = 1, NombreProveedor = "Distri Sur", Contacto = "c", Direccion = "d", IdUsuario = 1
        });
        _context.OrdenesCompra.Add(new OrdenesCompra
        {
            Id = 1,
            NumeroOrden = "OC-2027-0001",
            IdProveedor = 1,
            Estado = "Pendiente",
            FechaOrden = DateTime.Now,
            Currency = "EUR",
            IdUsuarioCreador = 7,
            FechaCreacion = DateTime.Now
        });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task ObtenerOrdenParaResponderAsync_Dueno_LaEncuentraTracked()
    {
        var orden = await _sut.ObtenerOrdenParaAgregarAsync(1, 1);

        Assert.NotNull(orden);
        Assert.Equal("OC-2027-0001", orden!.NumeroOrden);

        // Rastreada (sin AsNoTracking): los cambios se persisten con SaveChanges.
        orden.RespuestaProveedor = "Confirmada";
        await _context.SaveChangesAsync();

        var guardada = await _context.OrdenesCompra.AsNoTracking().FirstAsync(o => o.Id == 1);
        Assert.Equal("Confirmada", guardada.RespuestaProveedor);
    }

    [Fact]
    public async Task ObtenerOrdenParaResponderAsync_OtroUsuario_Null_AntiIdor()
    {
        var orden = await _sut.ObtenerOrdenParaAgregarAsync(1, 99);

        Assert.Null(orden);
    }

    [Fact]
    public async Task AgregarMensajeAsync_PersisteConAutor()
    {
        var resultado = await _sut.AgregarMensajeAsync(new MensajesOrdenCompra
        {
            IdOrdenCompra = 1,
            IdUsuarioAutor = 1,
            EsProveedor = true,
            Texto = "Enviamos manana",
            FechaCreacion = DateTime.Now
        });

        Assert.True(resultado.Success);

        var mensaje = await _context.MensajesOrdenCompra
            .Include(m => m.IdUsuarioAutorNavigation)
            .SingleAsync();
        Assert.Equal("Enviamos manana", mensaje.Texto);
        Assert.True(mensaje.EsProveedor);
        Assert.Equal("Usuario Proveedor", mensaje.IdUsuarioAutorNavigation.NombreCompleto);
    }

    [Fact]
    public async Task ObtenerOrdenParaProveedorAsync_IncluyeMensajesConAutor()
    {
        _context.MensajesOrdenCompra.Add(new MensajesOrdenCompra
        {
            IdOrdenCompra = 1, IdUsuarioAutor = 1, EsProveedor = true,
            Texto = "Hola", FechaCreacion = DateTime.Now
        });
        await _context.SaveChangesAsync();

        var orden = await _sut.ObtenerOrdenParaProveedorAsync(1, 1);

        Assert.NotNull(orden);
        var mensaje = Assert.Single(orden!.MensajesOrdenCompra);
        Assert.Equal("Hola", mensaje.Texto);
        Assert.Equal("Usuario Proveedor", mensaje.IdUsuarioAutorNavigation?.NombreCompleto);
    }

    /// <summary>
    /// Red de seguridad de la regresion 'Invalid column name UsuariosId': la
    /// navegacion inversa Usuarios.MensajesOrdenCompra DEBE estar emparejada
    /// (WithMany(u => u.MensajesOrdenCompra)). Si se dejaba con WithMany()
    /// vacio, EF creaba una relacion huerfana con FK sombra 'UsuariosId'
    /// (inexistente en la tabla) que reventaba solo en SQL Server. Los tests
    /// InMemory no lo cazan (no traducen a columnas), asi que se inspecciona
    /// el modelo EF directamente.
    /// </summary>
    [Fact]
    public void Modelo_RelacionMensajesUsuarios_FkExplicitaSinSombraUsuariosId()
    {
        var tipo = _context.Model.FindEntityType(typeof(MensajesOrdenCompra));
        Assert.NotNull(tipo);

        var fksUsuarios = tipo!.GetForeignKeys()
            .Where(fk => fk.PrincipalEntityType.ClrType == typeof(Usuarios))
            .ToList();

        // Exactly one relationship to Usuarios: no orphan navigation -> no shadow FK.
        Assert.Single(fksUsuarios);

        var fk = fksUsuarios[0];
        Assert.Contains(fk.Properties, p => p.Name == "IdUsuarioAutor");
        Assert.DoesNotContain(fk.Properties, p => p.Name == "UsuariosId");
    }

    /// <summary>
    /// Cubre el escenario real del bug "confirmar una orden con mensajes":
    /// ActualizarOrdenAsync sobre una orden RASTREADA cuyo grafo incluye los
    /// mensajes y sus autores (Usuarios). El fix sustituye Update() (que
    /// re-reccorre y re-rastrea todo el grafo -origen del conflicto de
    /// identidad 'Usuarios' en produccion-) por SaveChanges a secas.
    /// Nota: la condicion exacta de produccion es un estado de tracking de EF
    /// que no se reproduce de forma fiable en InMemory; este test verifica el
    /// camino feliz del codigo corregido y que la respuesta se persiste.
    /// </summary>
    [Fact]
    public async Task ActualizarOrdenAsync_OrdenRastreadaConMensajes_PersisteLaRespuesta()
    {
        // Mensaje para la orden: el grafo incluye al autor, como en el caso real.
        _context.MensajesOrdenCompra.Add(new MensajesOrdenCompra
        {
            IdOrdenCompra = 1, IdUsuarioAutor = 1, EsProveedor = true,
            Texto = "Hola", FechaCreacion = DateTime.Now
        });
        await _context.SaveChangesAsync();

        // Orden RASTREADA con mensaje + autor cargado (escenario "confirmar orden").
        var orden = await _sut.ObtenerOrdenParaAgregarAsync(1, 1);
        Assert.NotNull(orden);
        Assert.Single(orden!.MensajesOrdenCompra);

        // Se modifica la respuesta y se guarda a traves del repositorio.
        orden.RespuestaProveedor = "Confirmada";
        orden.FechaRespuestaProveedor = DateTime.Now;

        var resultado = await _sut.ActualizarOrdenAsync(orden);

        Assert.True(resultado.Success);
        var guardada = await _context.OrdenesCompra.AsNoTracking().FirstAsync(o => o.Id == 1);
        Assert.Equal("Confirmada", guardada.RespuestaProveedor);
    }
}