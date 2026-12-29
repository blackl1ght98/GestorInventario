namespace GestorInventario.Domain.Models;

/// <summary>
/// Auditoría de intentos de acceso: registra cada intento de login
/// (fase password y fase MFA, exitoso o fallido) y sirve de fuente de
/// verdad para el bloqueo por fuerza bruta.
///
/// La tabla se crea manualmente (el proyecto es DB-first, sin migraciones
/// EF) con el script crear_tabla_registro_intentos.sql de la raíz del
/// repositorio. UsuarioId va SIN clave ajena a propósito: el registro de
/// auditoría debe sobrevivir al borrado físico de un usuario.
/// </summary>
public partial class RegistroIntentoAcceso
{
    public int Id { get; set; }

    /// <summary>Id del usuario si existe; null cuando el email no corresponde a nadie.</summary>
    public int? UsuarioId { get; set; }

    /// <summary>Email intentado, normalizado (trim + minúsculas) al registrar.</summary>
    public string EmailIntentado { get; set; } = null!;

    /// <summary>Momento del intento, siempre en UTC.</summary>
    public DateTime IntentoUtc { get; set; }

    /// <summary>True si el intento fue correcto (credenciales válidas / código MFA correcto).</summary>
    public bool Exitoso { get; set; }

    /// <summary>Fase del intento: "Password" o "Mfa" (constantes en RegistroIntentosAcceso).</summary>
    public string Fase { get; set; } = null!;

    /// <summary>Motivo del fallo (solo cuando Exitoso = false); null si fue exitoso.</summary>
    public string? MotivoFallo { get; set; }

    /// <summary>IP de origen (IPv4/IPv6, máx. 45 caracteres). Bajo Docker Desktop suele ser la gateway.</summary>
    public string? IpOrigen { get; set; }

    /// <summary>User-Agent del cliente, truncado a 256 caracteres.</summary>
    public string? UserAgent { get; set; }
}
