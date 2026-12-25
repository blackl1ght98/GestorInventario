using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Services.Roles;

public class RoleService:IRoleService
{
    private readonly IUnitOfWork _unitOfWork;

    public RoleService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<OperationResult<string>> CambiarRol(int Id, int rolId)
    {
        var usuario = await _unitOfWork.UserRepository.ObtenerUsuarioPorIdAsync(Id);

        if (usuario == null)
        {
            return OperationResult<string>.Fail();
        }

        if (usuario.IdRolNavigation == null)
        {
            return OperationResult<string>.Fail();
        }

        // Obtener todos los roles disponibles
        var rolesDomainResult =  _unitOfWork.RoleRepository.ObtenerRoles().ToList();

        if (!rolesDomainResult.Any())
        {
            return OperationResult<string>.Fail();
        }

        // Buscar el nuevo rol
        var nuevoRol = rolesDomainResult.FirstOrDefault(r => r.Id == rolId);
        if (nuevoRol == null)
        {
            return OperationResult<string>.Fail();
           
        }

        // Evitar cambio innecesario
        if (usuario.IdRol == nuevoRol.Id)
        {
            return OperationResult<string>.Fail("El usuario ya tiene el rol seleccionado.");
           
        }

        usuario.IdRol = nuevoRol.Id;
        var actualizar = await _unitOfWork.UserRepository.ActualizarUsuarioAsync(usuario);
        if (!actualizar.Success)
        {
            return OperationResult<string>.Fail(actualizar.Message);
            
        }

        return OperationResult<string>.Ok();
    }
}