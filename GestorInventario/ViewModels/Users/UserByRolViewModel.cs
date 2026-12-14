using System.Diagnostics.CodeAnalysis;
using GestorInventario.Application.DTOS;
using GestorInventario.Application.DTOS.Role;

namespace GestorInventario.ViewModels.Users;

public class UserByRolViewModel : PagedViewModel<RoleUserDtoViewmodel>
{
    [SetsRequiredMembers]
    public UserByRolViewModel(PagedViewModel<RoleUserDtoViewmodel> origen) : base(origen) { }
    public int RolId { get; set; }
    public required ListRolDto TodosLosRoles { get; set; }
    public string NombreRol => TodosLosRoles?.Roles?.FirstOrDefault(r => r.Id == RolId)?.Nombre ?? "Rol desconocido";
}
