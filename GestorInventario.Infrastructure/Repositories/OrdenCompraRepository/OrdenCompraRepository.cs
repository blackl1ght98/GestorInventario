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

        // Consultas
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
            // Se declara IQueryable explícitamente para poder encadenar filtros
            // condicionales antes de aplicar la ordenación final.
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
                    // Se marca únicamente la entidad raíz: Update() recorrería
                    // el grafo completo (proveedor, líneas y mensajes) y podría
                    // provocar conflictos de seguimiento en Entity Framework.
                    _context.EntityModified(orden);
                    await _context.SaveChangesAsync();
                    return OperationResult<OrdenesCompra>.Ok(orden, "Orden de compra actualizada");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<OrdenesCompra>.Fail(
                    $"No se pudo actualizar la orden de compra: {ex.Message}");
            }
        }

        // Consultas del portal del proveedor

        public async Task<List<OrdenesCompra>> ObtenerOrdenesParaProveedorAsync(int idUsuario, string? estado = null)
        {
            // Las líneas son necesarias para mostrar el progreso de recepción
            // en el listado del portal.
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

        // Respuesta del proveedor y mensajes

        // Consulta de solo lectura para responder: no carga los autores de los
        // mensajes, de modo que el guardado posterior no arrastre entidades de
        // Usuarios innecesarias.
        public async Task<OrdenesCompra?> ObtenerOrdenParaResponderAsync(int idOrden, int idUsuario) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .Include(o => o.MensajesOrdenCompra)
                .FirstOrDefaultAsync(o => o.Id == idOrden && o.IdProveedorNavigation.IdUsuario == idUsuario);

        // Consulta para el hilo de mensajes: incluye los autores para mostrar
        // el nombre de quien escribió cada mensaje.
        public async Task<OrdenesCompra?> ObtenerOrdenParaAgregarAsync(int idOrden, int idUsuario) =>
            await _context.OrdenesCompra
                .Include(o => o.IdProveedorNavigation)
                .Include(o => o.DetalleOrdenCompra)
                .Include(o => o.MensajesOrdenCompra).ThenInclude(m => m.IdUsuarioAutorNavigation)
                .FirstOrDefaultAsync(o => o.Id == idOrden
                    && o.IdProveedorNavigation.IdUsuario == idUsuario);
        public async Task<OperationResult<OrdenesCompra>> RecibirOrdenAsync(OrdenesCompra orden)
        {
            try
            {
                return await _context.ExecuteInTransactionAsync(async () =>
                {
                    // Guardado único: la orden, sus líneas y los productos
                    // rastreados (stock y coste medio) se persisten juntos en
                    // una sola transacción.
                    await _context.UpdateEntityAsync(orden);
                    return OperationResult<OrdenesCompra>.Ok(orden, "Recepcion registrada correctamente");
                });
            }
            catch (DbUpdateException ex)
            {
                return OperationResult<OrdenesCompra>.Fail($"No se pudo registrar la recepcion: {ex.Message}");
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
