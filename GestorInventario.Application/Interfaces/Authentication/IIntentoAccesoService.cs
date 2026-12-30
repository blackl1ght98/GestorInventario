using GestorInventario.Application.DTOS.Auth;

namespace GestorInventario.Application.Interfaces.Authentication;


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
