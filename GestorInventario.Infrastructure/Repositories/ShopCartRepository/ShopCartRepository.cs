using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Repositories.ShopCartRepository
{
    public class ShopCartRepository : IShopCartRepository
    {
        private readonly GestorInventarioContext _context;     
        private readonly ILogger<ShopCartRepository> _logger;         
      
        public ShopCartRepository(GestorInventarioContext context,  
            ILogger<ShopCartRepository> logger )
        {
            _context = context;        
            _logger = logger;                
           
        }

        // Obtener el shopCart del usuario (Pedidos con EsCarrito = 1)
        public async Task<Pedidos> ObtenerCarritoUsuario(int userId)
        {
            var carrito = await _context.Pedidos
                .FirstOrDefaultAsync(x => x.IdUsuario == userId && x.EsCarrito);
            return carrito;
            
        }
        public async Task<List<Pedidos>> ObtenerCarritosActivosAsync(int userId)=> await _context.Pedidos
               .Include(p => p.DetallePedido)
               .Where(p => p.IdUsuario == userId && p.EsCarrito)
               .ToListAsync();

        // Obtener ítems del shopCart (DetallePedido para un Pedido con EsCarrito = 1)
        public async Task<List<DetallePedido>> ObtenerItemsDelCarritoUsuario(int pedidoId) =>
            await _context.DetallePedido.DelPedido(pedidoId).ToListAsync();

        // Obtener un ítem específico del shopCart por ID
        public async Task<DetallePedido> ItemsDelCarrito(int id)
        {
            var item = await _context.DetallePedido
                .FirstOrDefaultAsync(x => x.Id == id);
            return item;
        }


        // Obtener ítems con datos relacionados (product y proveedor)
        public IQueryable<DetallePedido> ObtenerItemsConDetalles(int pedidoId) =>
            _context.DetallePedido.DelPedido(pedidoId).ConProducto(conProveedor: true);

        // Obtener monedas disponibles
        public async Task<List<Moneda>> ObtenerMoneda()
        {
            var monedas = await _context.Moneda.ToListAsync();
            return monedas;
        }    
        public async Task<List<Pedidos>> ObtenerCarritosAbandonadosAsync(DateTime cutoff)
        {
            return await _context.Pedidos
                .Where(p => p.EsCarrito && p.FechaPedido < cutoff)
                .ToListAsync();
        }
    }
}