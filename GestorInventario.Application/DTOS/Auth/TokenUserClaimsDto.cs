namespace GestorInventario.Application.DTOS.Auth;

public class TokenUserClaimsDto
{
    public string userEmail { get; set; }
    public string nombreRol { get; set; }
    public int usuarioId { get; set; }
}