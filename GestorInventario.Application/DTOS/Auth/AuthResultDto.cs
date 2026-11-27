namespace GestorInventario.Application.DTOS.Auth;

public class AuthResultDto
{
    public int Id { get; set; }
    public bool RequiresMfa { get; set; }
}