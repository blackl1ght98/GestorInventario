using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.CarritoRepository
{
    public class CarritoRepository : ICarritoRepository
    {
        private readonly GestorInventarioContext _context;     
        public CarritoRepository(GestorInventarioContext context
        )
        {
            _context = context;        
        }

        // Obtener el carrito del usuario (Pedidos con EsCarrito = 1)
        public async Task<Pedidos> ObtenerCarritoUsuarioAsync(int userId) =>
            await _context.Pedidos
                .FirstOrDefaultAsync(x => x.IdUsuario == userId && x.EsCarrito);
        public async Task<List<Pedidos>> ObtenerCarritosActivosAsync(int userId)=> await _context.Pedidos
               .Include(p => p.DetallePedido)
               .Where(p => p.IdUsuario == userId && p.EsCarrito)
               .ToListAsync();

        // Obtener ítems del carrito (DetallePedido para un Pedido con EsCarrito = 1)
        public async Task<List<DetallePedido>> ObtenerItemsDelCarritoAsync(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ToListAsync();

        // Obtener un ítem específico del carrito por ID, restringido a sus carrito (evita IDOR)
        public async Task<DetallePedido?> ObtenerItemDelCarritoAsync(int id, int usuarioId) =>
            await _context.DetallePedido.FirstOrDefaultAsync(x =>
                x.Id == id && x.Pedido!.IdUsuario == usuarioId && x.Pedido.EsCarrito);


        // Obtener ítems con datos relacionados (product y proveedor)
        public async Task<List<DetallePedido>> ObtenerItemsConProductoYProveedorAsync(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ConProducto(conProveedor: true).ToListAsync();

        // Obtener monedas disponibles
        public async Task<List<Moneda>> ObtenerMonedasAsync() =>
            await _context.Moneda.ToListAsync();    
        public async Task<List<Pedidos>> ObtenerCarritosAbandonadosAsync(DateTime cutoff)
        {
            return await _context.Pedidos
                .Where(p => p.EsCarrito && p.FechaPedido < cutoff)
                .ToListAsync();
        }
    }
}