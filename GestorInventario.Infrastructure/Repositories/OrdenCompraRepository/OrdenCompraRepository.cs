using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.OrdenCompraRepository
{
    public class OrdenCompraRepository : IOrdenCompraRepository
    {
        private readonly GestorInventarioContext _context;

        public OrdenCompraRepository(GestorInventarioContext context)
        {
            _context = context;
        }

        // Consulta
        public async Task<OrdenesCompra?> ObtenerOrdenConDetallesAsync(int id) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra).ThenInclude(d => d.IdProductoNavigation)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);

        public async Task<OrdenesCompra?> ObtenerOrdenParaModificarAsync(int id) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .FirstOrDefaultAsync(o => o.Id == id);

        public async Task<List<OrdenesCompra>> ObtenerOrdenesAsync(int? idProveedor = null, string? estado = null)
        {
            // IQueryable explicito: los Where condicionales devuelven
            // IQueryable, no IOrderedQueryable (el OrderBy va al final).
            IQueryable<OrdenesCompra> query = _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .AsNoTracking();

            if (idProveedor.HasValue)
                query = query.Where(o => o.IdProveedor == idProveedor.Value);

            if (!string.IsNullOrWhiteSpace(estado))
                query = query.Where(o => o.Estado == estado);

            return await query.OrderByDescending(o => o.FechaOrden).ToListAsync();
        }

        public async Task<string?> ObtenerUltimoNumeroOrdenAsync(string prefijo) =>
            await _context.OrdenesCompra
                .Where(o => o.NumeroOrden.StartsWith(prefijo))
                .OrderByDescending(o => o.NumeroOrden)
                .Select(o => o.NumeroOrden)
                .FirstOrDefaultAsync();

        // Operaciones
        public async Task<OperationResult<OrdenesCompra>> AgregarOrdenAsync(OrdenesCompra orden)
        {
            try
            {
               
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    await _context.AddEntityAsync(orden);
                    return OperationResult<OrdenesCompra>.Ok(orden, "Orden de compra creada");
                });
            }
            catch (DbUpdateException ex)
            {
             
                return OperationResult<OrdenesCompra>.Fail(
                    $"No se pudo guardar la orden de compra: {ex.Message}");
            }
        }

        public async Task<OperationResult<OrdenesCompra>> ActualizarOrdenAsync(OrdenesCompra orden)
        {
            try
            {
               
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    await _context.UpdateEntityAsync(orden);
                    return OperationResult<OrdenesCompra>.Ok(orden, "Orden de compra actualizada");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<OrdenesCompra>.Fail(
                    $"No se pudo actualizar la orden de compra: {ex.Message}");
            }
        }

        // --- Portal del proveedor  ---

        public async Task<List<OrdenesCompra>> ObtenerOrdenesParaProveedorAsync(int idUsuario, string? estado = null)
        {
            
            IQueryable<OrdenesCompra> query = _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .AsNoTracking()
                .Where(o => o.IdProveedorNavigation.IdUsuario == idUsuario);

            if (!string.IsNullOrWhiteSpace(estado))
                query = query.Where(o => o.Estado == estado);

            return await query.OrderByDescending(o => o.FechaOrden).ToListAsync();
        }

        public async Task<OrdenesCompra?> ObtenerOrdenParaProveedorAsync(int idOrden, int idUsuario) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra).ThenInclude(d => d.IdProductoNavigation)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == idOrden
                    && o.IdProveedorNavigation.IdUsuario == idUsuario);

        public async Task<List<int>> ObtenerUsuariosPorProveedorAsync(int idProveedor) =>
            await _context.Proveedores
                .Where(p => p.Id == idProveedor)
                .Select(p => p.IdUsuario)
                .ToListAsync();

        public async Task<bool> EsProveedorAsync(int idUsuario) =>
            await _context.Proveedores.AnyAsync(p => p.IdUsuario == idUsuario);

        // --- Gestión interna  ---

        public async Task<OperationResult<string>> RecibirOrdenAsync(
            OrdenesCompra orden, IReadOnlyDictionary<int, int> cantidadesRecibidasPorLinea)
        {
            try
            {
              
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    foreach (var (idLinea, recibida) in cantidadesRecibidasPorLinea)
                    {
                        if (recibida <= 0) continue;

                        var linea = orden.DetalleOrdenCompra.FirstOrDefault(d => d.Id == idLinea);
                        if (linea is null) continue; // defensivo: el servicio ya valido

                        linea.CantidadRecibida += recibida;

                        var producto = await _context.Productos
                            .FirstOrDefaultAsync(p => p.Id == linea.IdProducto);
                        if (producto is null) continue; // defensivo: el servicio ya valido

                        // Coste medio ponderado: (stock_viejo * coste_viejo +
                        // recibido * coste_unit) / stock_nuevo. Sin stock
                        // previo, el coste pasa a ser el de la compra.
                        var stockAntes = producto.Cantidad;
                        var stockNuevo = stockAntes + recibida;
                        producto.Cantidad = stockNuevo;
                        producto.CostoPromedio = stockNuevo > 0
                            ? Math.Round((stockAntes * producto.CostoPromedio + recibida * linea.CostoUnitario) / stockNuevo, 2)
                            : linea.CostoUnitario;

                        await _context.UpdateEntityAsync(producto);
                    }

                    orden.FechaModificacion = DateTime.Now;
                    await _context.UpdateEntityAsync(orden);
                    return OperationResult<string>.Ok("Recepcion registrada");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<string>.Fail(
                    $"No se pudo registrar la recepcion: {ex.Message}");
            }
        }
    }
}
