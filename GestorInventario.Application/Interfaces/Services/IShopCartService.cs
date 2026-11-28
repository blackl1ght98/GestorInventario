using GestorInventario.Application.DTOS.ShopCart;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IShopCartService
    {
        Task EliminarCarritoActivoAsync();
        Task<OperationResult<int>> CrearCarritoUsuario(int userId);
        Task<OperationResult<string>> Incremento(int id);
        Task<OperationResult<string>> AgregarProductoAlCarrito(AddProductShopCartDto productoDto);
        Task<OperationResult<string>> Decremento(int id);
        Task<OperationResult<string>> EliminarProductoCarrito(int id);
    }
}
