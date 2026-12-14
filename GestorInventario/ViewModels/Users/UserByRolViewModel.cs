using System.Diagnostics.CodeAnalysis;
using GestorInventario.Application.DTOS;
using GestorInventario.Application.DTOS.Role;

namespace GestorInventario.ViewModels.Users;

public class UserByRolViewModel 
{

    public int RolId { get; set; }
    public required ListRolDto TodosLosRoles { get; set; }
    public string NombreRol => TodosLosRoles?.Roles?.FirstOrDefault(r => r.Id == RolId)?.Nombre ?? "Rol desconocido";
}
