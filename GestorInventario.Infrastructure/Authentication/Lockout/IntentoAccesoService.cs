using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Authentication.Lockout;

/// <summary>
/// Registro de intentos de acceso y bloqueo por fuerza bruta. Los datos
/// viven en la tabla RegistroIntentoAcceso (DB-first, creada por
/// crear_tabla_registro_intentos.sql) y se accede a ellos EXCLUSIVAMENTE
/// a través de IRegistroIntentosAccesoRepository: este servicio no conoce
/// el GestorInventarioContext.
///
/// Fail-open en lectura y escritura: un fallo de BD se loguea y el login
/// continúa sin bloqueo, para que un problema de esquema o de BD no tumbe
/// la autenticación entera. ExecuteWriteAsync propaga la excepción
/// (rollback + throw), de modo que el fail-open vive aquí, no en el
/// repositorio.
/// </summary>
public sealed class IntentoAccesoService : IIntentoAccesoService
{
    private const int MaxIpLength = 45;    // IPv6 máximo
    private const int MaxUserAgentLength = 256;

    private readonly IRegistroIntentosAccesoRepository _repository;
    private readonly ICurrentUserAccessor _currentUser;
    private readonly ILogger<IntentoAccesoService> _logger;
    private readonly int _maxFallos;
    private readonly int _ventanaMinutos;
    private readonly int _bloqueoMinutos;

    public IntentoAccesoService(
        IRegistroIntentosAccesoRepository repository,
        ICurrentUserAccessor currentUser,
        IConfiguration configuration,
        ILogger<IntentoAccesoService> logger)
    {
        _repository = repository;
        _currentUser = currentUser;
        _logger = logger;

        var envConfig = new EnvironmentConfig(configuration);
        _maxFallos = envConfig.LoginMaxFallos;
        _ventanaMinutos = envConfig.LoginVentanaMinutos;
        _bloqueoMinutos = envConfig.LoginBloqueoMinutos;
    }

    public async Task<BloqueoAcceso> EvaluarBloqueoAsync(string email)
    {
        var emailNormalizado = Normalizar(email);
        if (string.IsNullOrEmpty(emailNormalizado))
            return new BloqueoAcceso(false, 0);

        try
        {
            var ahora = DateTime.UtcNow;
            var desde = ahora.AddMinutes(-_ventanaMinutos);

            var fallosRecientes = await _repository.ObtenerFallosRecientesAsync(emailNormalizado, desde);

            if (fallosRecientes.Count < _maxFallos)
                return new BloqueoAcceso(false, 0);

            // El bloqueo cuenta desde el ÚLTIMO fallo: si ese momento más la
            // duración del bloqueo ya quedó atrás, el email vuelve a estar
            // habilitado (los fallos viejos pueden seguir dentro de la
            // ventana, pero no bloquean por sí solos).
            var finBloqueo = fallosRecientes.Max().AddMinutes(_bloqueoMinutos);
            if (finBloqueo <= ahora)
                return new BloqueoAcceso(false, 0);

            var minutosRestantes = (int)Math.Ceiling((finBloqueo - ahora).TotalMinutes);
            return new BloqueoAcceso(true, Math.Max(1, minutosRestantes));
        }
        catch (Exception ex)
        {
            // Fail-open: tabla inexistente, BD caída, etc. → no bloquear,
            // pero dejar el error visible en los logs.
            _logger.LogError(ex,
                "No se pudo evaluar el bloqueo para {Email}: el login continúa sin bloqueo por fuerza bruta.",
                emailNormalizado);
            return new BloqueoAcceso(false, 0);
        }
    }

    public async Task RegistrarIntentoAsync(
        string email, int? usuarioId, bool exitoso, string fase, string? motivoFallo = null)
    {
        var emailNormalizado = Normalizar(email);
        if (string.IsNullOrEmpty(emailNormalizado))
            return;

        try
        {
            var registro = new RegistroIntentoAcceso
            {
                UsuarioId = usuarioId,
                EmailIntentado = emailNormalizado,
                IntentoUtc = DateTime.UtcNow,
                Exitoso = exitoso,
                Fase = fase,
                MotivoFallo = motivoFallo,
                IpOrigen = Truncar(_currentUser.GetClientIpAddress(), MaxIpLength),
                UserAgent = Truncar(_currentUser.GetClientUserAgent(), MaxUserAgentLength)
            };

            var resultado = await _repository.AgregarIntentoAsync(registro);
            if (!resultado.Success)
            {
                _logger.LogError(
                    "No se pudo registrar el intento de acceso (fase {Fase}, email {Email}): {Mensaje}. Auditoría degradada.",
                    fase, emailNormalizado, resultado.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No se pudo registrar el intento de acceso (fase {Fase}, email {Email}): auditoría degradada.",
                fase, emailNormalizado);
        }
    }

    /// <summary>
    /// Trim + minúsculas: el conteo de fallos debe ser determinista e
    /// independiente de mayúsculas y espacios del cliente.
    /// </summary>
    private static string Normalizar(string? email) =>
        string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();

    private static string? Truncar(string? valor, int maximo) =>
        string.IsNullOrEmpty(valor) ? null : valor.Length <= maximo ? valor : valor[..maximo];
}
