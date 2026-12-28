namespace GestorInventario.Application.DTOS.Auth;

public class TokenUserClaimsDto
{
    public string UserEmail { get; set; } = string.Empty;
    public string NombreRol { get; set; } = string.Empty;
    public int UsuarioId { get; set; }
}