namespace GestorInventario.ViewModels.Rol;

public class RolUserViewmodel
{
    public string NombreCompleto { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string NombreRol { get; set; } = null!;
    public int UsuarioId { get; set; }
}