namespace GestorInventario.Application.DTOS.Usuario;

/// <summary>
/// Datos compartidos por la confirmación de registro y la confirmación de cambio de correo:
/// identificador del usuario y token recibido en el enlace.
/// </summary>
public class ConfirmarTokenDto
{
    public int UserId { get; set; }
    public string? Token { get; set; }
}
