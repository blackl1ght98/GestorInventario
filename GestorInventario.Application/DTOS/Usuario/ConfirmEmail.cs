namespace GestorInventario.Application.DTOS.Usuario;

public class ConfirmEmail
{
    public int UserId { get; set; }
    public string? Token { get; set; }
}