using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IProductoService
    {
        Task<OperationResult<string>> CrearProductoAsync(CrearProductoConImagenDto model);
        Task<OperationResult<string>> EditarProductoAsync(EditarProductoDto model, int usuarioId);

        Task<OperationResult<string>> EliminarProductoAsync(int id);
    }
}
