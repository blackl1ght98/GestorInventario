namespace GestorInventario.ViewModels.Users;

public class UserViewmodel
{
    public int Id { get; set; }
    public bool BajaUsuario { get; set; }
    public string NombreCompleto { get; set; } = null!;
    public string Email { get; set; } = null!;
    public DateTime FechaRegistro { get; set; }
    public string NombreRol { get; set; } = null!;
    
}