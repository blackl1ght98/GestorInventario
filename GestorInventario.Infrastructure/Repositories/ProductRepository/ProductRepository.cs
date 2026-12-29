using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.ProductRepository
{
    public class ProductRepository : IProductRepository
    {
        private readonly GestorInventarioContext _context;

        public ProductRepository(GestorInventarioContext context)
        {
            _context = context;
        }

        public IQueryable<Productos> ObtenerTodosLosProductos() =>
            _context.Productos.ConProveedor().OrderBy(p => p.Id);

        public async Task<bool> ObtenerCodigoUPCAsync(string code) =>
            await _context.Productos.AnyAsync(p => p.CodigoBarras == code);

        public async Task<OperationResult<Productos>> AgregarProductoAsync(Productos producto)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(producto);
                return OperationResult<Productos>.Ok();
            });
        }
    

        public async Task<bool> ExisteNombreProductoAsync(string nombre) =>
            await _context.Productos.AnyAsync(x => x.NombreProducto == nombre);

        public async Task<List<Proveedores>> ObtenerProveedoresAsync() =>
            await _context.Proveedores.ConUsuario(incluirUsuario: false).ToListAsync();

        public async Task<Productos> ObtenerProductoPorIdAsync(int id) =>
            (await _context.Productos.ConProveedor().FirstOrDefaultAsync(m => m.Id == id))!;

        public async Task<List<Productos>> ObtenerProductosPorIdsAsync(IEnumerable<int> ids) =>
            await _context.Productos
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

        public async Task<Productos> ObtenerProductoCompletoAsync(int Id) =>
            (await _context.Productos
                .ConProveedor()
                .Include(p => p.DetallePedido)
                .ThenInclude(dp => dp.Pedido)
                .FirstOrDefaultAsync(m => m.Id == Id))!;

        public async Task<DetallePedido> ObtenerDetallesCarritoAsync(int idCarrito, int idProducto) =>
            (await _context.DetallePedido
                .DelPedido(idCarrito)
                .FirstOrDefaultAsync(d => d.ProductoId == idProducto))!;

        public async Task<OperationResult<Productos>> EliminarProductoAsync(Productos producto)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.DeleteEntityAsync(producto);
                return OperationResult<Productos>.Ok();
            });
        }
    

        public async Task<OperationResult<Productos>> ActualizarProductoAsync(Productos producto)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                _context.Entry(producto).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                _context.Entry(producto).State = EntityState.Detached;
                return OperationResult<Productos>.Ok(producto);
            });
        }
    }
}