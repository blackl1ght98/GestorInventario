using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services;

public interface IRoleService
{
    Task<OperationResult<string>> CambiarRol(int Id, int rolId);


}