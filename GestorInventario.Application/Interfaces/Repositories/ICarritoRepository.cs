using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface ICarritoRepository
    {
        //Consultas
        Task<Pedidos> ObtenerCarritoUsuarioAsync(int userId);
        Task<List<DetallePedido>> ObtenerItemsDelCarritoAsync(int pedidoId);
        Task<DetallePedido?> ObtenerItemDelCarritoAsync(int id, int usuarioId);
        Task<List<DetallePedido>> ObtenerItemsConProductoYProveedorAsync(int pedidoId);
        Task<List<Moneda>> ObtenerMonedasAsync();       
        Task<List<Pedidos>> ObtenerCarritosActivosAsync(int userId);
        Task<List<Pedidos>> ObtenerCarritosAbandonadosAsync(DateTime cutoff);
    }
}
