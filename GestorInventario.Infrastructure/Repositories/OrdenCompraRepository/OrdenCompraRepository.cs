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
                .Include(o => o.MensajesOrdenCompra).ThenInclude(m => m.IdUsuarioAutorNavigation)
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
            
            // El Include de lineas alimenta la columna de progreso/lineas del
            // listado del portal: sin el, Lineas llegaba vacia y se mostraba 0.
            IQueryable<OrdenesCompra> query = _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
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
                .Include(o => o.MensajesOrdenCompra).ThenInclude(m => m.IdUsuarioAutorNavigation)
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

     

      

        // --- Respuesta del proveedor y mensajes (ronda 3) ---
        public async Task<OrdenesCompra?> ObtenerOrdenParaResponderAsync(int idOrden, int idUsuario) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .Include(o => o.MensajesOrdenCompra)
                .FirstOrDefaultAsync(o => o.Id == idOrden && o.IdProveedorNavigation.IdUsuario == idUsuario);
        public async Task<OrdenesCompra?> ObtenerOrdenParaAgregarAsync(int idOrden, int idUsuario) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .Include(o => o.MensajesOrdenCompra).ThenInclude(m => m.IdUsuarioAutorNavigation)
                .FirstOrDefaultAsync(o => o.Id == idOrden
                    && o.IdProveedorNavigation.IdUsuario == idUsuario);
        public async Task<OperationResult<string>> ActualizarOrdenCompraAsync(OrdenesCompra compra)
        {
            try
            {
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    await _context.UpdateEntityAsync(compra);
                    return OperationResult<string>.Ok("Mensaje registrado");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<string>.Fail($"No se pudo registrar el mensaje: {ex.Message}");
            }
        }
        public async Task<OperationResult<string>> AgregarMensajeAsync(MensajesOrdenCompra mensaje)
        {
            try
            {
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    await _context.AddEntityAsync(mensaje);
                    return OperationResult<string>.Ok("Mensaje registrado");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<string>.Fail($"No se pudo registrar el mensaje: {ex.Message}");
            }
        }
    }
}
