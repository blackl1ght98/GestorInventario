using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Authentication.Lockout;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Repositories.RegistroIntentosAccesoRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication;

public class IntentoAccesoServiceTests : IDisposable
{
    private const string Email = "usuario@test.com";

    private readonly GestorInventarioContext _context;
    private readonly RegistroIntentosAccesoRepository _repository;
    private readonly Mock<ICurrentUserAccessor> _accessor = new();

    public IntentoAccesoServiceTests()
    {
        var options = new DbContextOptionsBuilder<GestorInventarioContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new GestorInventarioContext(options);
        _repository = new RegistroIntentosAccesoRepository(_context);

        _accessor.Setup(a => a.GetClientIpAddress()).Returns("203.0.113.7");
        _accessor.Setup(a => a.GetClientUserAgent()).Returns("Mozilla/5.0 (test)");
    }

    public void Dispose() => _context.Dispose();

    private IntentoAccesoService CrearSut(int maxFallos = 5, int ventana = 15, int bloqueo = 15)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Login:MaxFallos"] = maxFallos.ToString(),
                ["Login:VentanaMinutos"] = ventana.ToString(),
                ["Login:BloqueoMinutos"] = bloqueo.ToString()
            })
            .Build();

        return new IntentoAccesoService(
            _repository,
            _accessor.Object,
            config,
            Mock.Of<ILogger<IntentoAccesoService>>());
    }

    private async Task SembrarFallos(string email, int cantidad, TimeSpan? antiguedad = null)
    {
        var momento = DateTime.UtcNow - (antiguedad ?? TimeSpan.Zero);

        for (var i = 0; i < cantidad; i++)
        {
            _context.RegistroIntentoAcceso.Add(new RegistroIntentoAcceso
            {
                EmailIntentado = email,
                IntentoUtc = momento,
                Exitoso = false,
                Fase = RegistroIntentosAcceso.FasePassword,
                MotivoFallo = RegistroIntentosAcceso.MotivoCredencialesInvalidas
            });
        }

        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_CuatroFallos_NoBloquea()
    {
        await SembrarFallos(Email, 4);
        var sut = CrearSut();

        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.False(resultado.Bloqueado);
        Assert.Equal(0, resultado.MinutosRestantes);
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_CincoFallos_Bloquea()
    {
        await SembrarFallos(Email, 5);
        var sut = CrearSut();

        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.True(resultado.Bloqueado);
        Assert.Equal(15, resultado.MinutosRestantes);
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_FallosFueraDeLaVentana_NoBloquea()
    {
        // Ventana por defecto: 15 minutos; los fallos se siembran a 20.
        await SembrarFallos(Email, 5, antiguedad: TimeSpan.FromMinutes(20));
        var sut = CrearSut();

        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.False(resultado.Bloqueado);
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_BloqueoExpirado_NoBloquea()
    {
        // Config a medida: 5 fallos / ventana 15 / bloqueo 5 minutos.
        // Último fallo hace 10 min → el bloqueo venció hace 5.
        await SembrarFallos(Email, 5, antiguedad: TimeSpan.FromMinutes(10));
        var sut = CrearSut(maxFallos: 5, ventana: 15, bloqueo: 5);

        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.False(resultado.Bloqueado);
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_IntentosExitosos_NoCuentanComoFallos()
    {
        var momento = DateTime.UtcNow;
        for (var i = 0; i < 10; i++)
        {
            _context.RegistroIntentoAcceso.Add(new RegistroIntentoAcceso
            {
                EmailIntentado = Email,
                IntentoUtc = momento,
                Exitoso = true,
                Fase = RegistroIntentosAcceso.FasePassword
            });
        }
        await _context.SaveChangesAsync();

        var sut = CrearSut();
        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.False(resultado.Bloqueado);
    }

    [Fact]
    public async Task RegistrarIntentoAsync_NormalizaEmailYGardaIpYUserAgent()
    {
        var sut = CrearSut();

        await sut.RegistrarIntentoAsync(
            "  Usuario@TEST.COM  ",
            7,
            false,
            RegistroIntentosAcceso.FasePassword,
            RegistroIntentosAcceso.MotivoCredencialesInvalidas);

        var fila = await _context.RegistroIntentoAcceso.SingleAsync();

        Assert.Equal("usuario@test.com", fila.EmailIntentado);
        Assert.Equal(7, fila.UsuarioId);
        Assert.False(fila.Exitoso);
        Assert.Equal(RegistroIntentosAcceso.FasePassword, fila.Fase);
        Assert.Equal(RegistroIntentosAcceso.MotivoCredencialesInvalidas, fila.MotivoFallo);
        Assert.Equal("203.0.113.7", fila.IpOrigen);
        Assert.Equal("Mozilla/5.0 (test)", fila.UserAgent);
    }

    [Fact]
    public async Task RegistrarYCincoFallosConDistintasMayusculas_Bloquea()
    {
        // End-to-end de la normalización: cinco escrituras con mayúsculas y
        // espacios distintos deben contar como el MISMO email.
        var sut = CrearSut();

        await sut.RegistrarIntentoAsync("Usuario@Test.com", null, false, RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoCredencialesInvalidas);
        await sut.RegistrarIntentoAsync("USUARIO@test.com", null, false, RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoCredencialesInvalidas);
        await sut.RegistrarIntentoAsync("usuario@TEST.com", null, false, RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoCredencialesInvalidas);
        await sut.RegistrarIntentoAsync(" Usuario@Test.com ", null, false, RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoCredencialesInvalidas);
        await sut.RegistrarIntentoAsync("usuario@test.com", 3, false, RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoCredencialesInvalidas);

        var resultado = await sut.EvaluarBloqueoAsync("USUARIO@TEST.COM");

        Assert.True(resultado.Bloqueado);
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_EmailVacio_NoBloquea()
    {
        var sut = CrearSut();

        var resultado = await sut.EvaluarBloqueoAsync("   ");

        Assert.False(resultado.Bloqueado);
    }

    [Fact]
    public async Task RegistrarIntentoAsync_EmailVacio_NoInsertaNada()
    {
        var sut = CrearSut();

        await sut.RegistrarIntentoAsync(string.Empty, null, false, RegistroIntentosAcceso.FasePassword);

        Assert.Equal(0, await _context.RegistroIntentoAcceso.CountAsync());
    }

    [Fact]
    public async Task EvaluarBloqueoAsync_BdRota_NoLanzaYNoBloquea_FailOpen()
    {
        var sut = CrearSut();
        _context.Dispose(); // simula BD caída / contexto muerto

        var resultado = await sut.EvaluarBloqueoAsync(Email);

        Assert.False(resultado.Bloqueado);
    }

    [Fact]
    public async Task RegistrarIntentoAsync_BdRota_NoLanzaExcepcion_FailOpen()
    {
        var sut = CrearSut();
        _context.Dispose();

        var ex = await Record.ExceptionAsync(() =>
            sut.RegistrarIntentoAsync(Email, null, false, RegistroIntentosAcceso.FasePassword));

        Assert.Null(ex);
    }
}
