using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface ICarritoService
    {
        Task EliminarCarritoActivoAsync();
        Task<OperationResult<int>> ObtenerOCrearCarritoUsuarioAsync(int userId);
        Task<OperationResult<string>> IncrementarCantidadAsync(int id);
        Task<OperationResult<string>> AgregarProductoAlCarritoAsync(AddProductShopCartDto productoDto);
        Task<OperationResult<string>> DecrementarCantidadAsync(int id);
        Task<OperationResult<string>> EliminarProductoCarritoAsync(int id);
    }
}
