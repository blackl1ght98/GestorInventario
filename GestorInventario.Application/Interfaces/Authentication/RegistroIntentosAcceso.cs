namespace GestorInventario.Application.Interfaces.Authentication;

/// <summary>
/// Constantes de fase y motivo de fallo usadas al registrar intentos de
/// acceso en la tabla RegistroIntentoAcceso. Deben coincidir con lo
/// documentado en crear_tabla_registro_intentos.sql.
/// </summary>
public static class RegistroIntentosAcceso
{
    /// <summary>Fase de credenciales (email + contraseña).</summary>
    public const string FasePassword = "Password";

    /// <summary>Fase de código MFA.</summary>
    public const string FaseMfa = "Mfa";

    /// <summary>El email intentado no corresponde a ningún usuario.</summary>
    public const string MotivoUsuarioNoExiste = "UsuarioNoExiste";

    /// <summary>Credenciales incorrectas en la fase password.</summary>
    public const string MotivoCredencialesInvalidas = "CredencialesInvalidas";

    /// <summary>Código MFA incorrecto.</summary>
    public const string MotivoCodigoMfaInvalido = "CodigoMfaInvalido";

    /// <summary>Se superó el número máximo de intentos de código MFA.</summary>
    public const string MotivoIntentosMfaSuperados = "IntentosMfaSuperados";
}
