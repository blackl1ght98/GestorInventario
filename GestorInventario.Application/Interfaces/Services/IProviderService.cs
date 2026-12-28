using GestorInventario.Application.DTOS.Proveedor;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services;

public interface IProviderService
{
    Task<OperationResult<string>> CrearProveedorAsync(CrearProveedorDto model);
    Task<OperationResult<string>> EditarProveedorAsync(EditarProveedorDto model);
    Task<OperationResult<string>> EliminarProveedorAsync(int Id);
}