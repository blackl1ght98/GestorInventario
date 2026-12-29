namespace GestorInventario.Application.Interfaces.Authentication;

/// <summary>
/// Registra los intentos de acceso (fase password y MFA, exitosos y
/// fallidos) en la tabla RegistroIntentoAcceso y evalúa el bloqueo por
/// fuerza bruta: LOGIN_MAX_FALLOS fallos en LOGIN_VENTANA_MINUTOS bloquean
/// el email durante LOGIN_BLOQUEO_MINUTOS (defaults 5/15/15).
///
/// La implementación es fail-open: si la BD falla, se loguea el error y el
/// flujo de login continúa (la disponibilidad del login manda sobre el
/// bloqueo; el fallo queda visible en los logs).
/// </summary>
public interface IIntentoAccesoService
{
    /// <summary>
    /// Evalúa si un email está bloqueado por acumulación de fallos dentro
    /// de la ventana configurada. Normaliza el email (trim + minúsculas).
    /// </summary>
    Task<BloqueoAcceso> EvaluarBloqueoAsync(string email);

    /// <summary>
    /// Registra un intento de acceso. Obtiene IP y User-Agent del contexto
    /// HTTP actual y normaliza el email (trim + minúsculas). No lanza
    /// excepciones si el registro falla (fail-open con log de error).
    /// </summary>
    Task RegistrarIntentoAsync(string email, int? usuarioId, bool exitoso, string fase, string? motivoFallo = null);
}
