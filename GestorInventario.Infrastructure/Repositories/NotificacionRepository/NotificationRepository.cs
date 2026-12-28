using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.NotificacionRepository
{
    public class NotificationRepository : INotificationRepository
    {
        private readonly GestorInventarioContext _context;

        public NotificationRepository(GestorInventarioContext context)
        {
            _context = context;
        }

        public async Task<OperationResult<string>> CrearNotificacionAsync(Notificacion notificacion)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
               await _context.AddEntityAsync(notificacion);
                return OperationResult<string>.Ok();
            });
        }
           
       
        public IQueryable<Notificacion> ObtenerNotificaciones(int usuarioId)
        {
            var notificaciones = _context.Notificacion.Where(u=>u.UsuarioId==usuarioId).OrderByDescending(x=>x.FechaCreacion).AsQueryable();
            return notificaciones;
        }
        public async Task<OperationResult<string>> MarcarNotificacionComoLeidaAsync(int id, int usuarioId)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                var notificacion = await _context.Notificacion.FirstOrDefaultAsync(n => n.Id == id && n.UsuarioId == usuarioId);
                if (notificacion is null)
                    return OperationResult<string>.Fail();

                notificacion.Leida = true;
                await _context.UpdateEntityAsync(notificacion);
                return OperationResult<string>.Ok("Notificacion marcada con exito");
            });
        }
        public async Task<OperationResult<string>> MarcarTodasNotificacionesComoLeidasAsync(int usuarioId)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                
                int filasAfectadas = await _context.Notificacion
                    .Where(n => n.UsuarioId == usuarioId && !n.Leida)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(n => n.Leida, true));
                
                return OperationResult<string>.Ok(
                    $"{filasAfectadas} notificación(es) marcada(s) como leídas.");
            });
        }
        public async Task<int> EliminarNotificacionesAntiguasAsync(DateTime cutoff)
        {
            return await _context.Notificacion
                .Where(n => n.FechaCreacion < cutoff)
                .ExecuteDeleteAsync();
        }
        public async Task<int> ContarNoLeidasAsync(int usuarioId)
        {
            return await _context.Notificacion
                .Where(n => n.UsuarioId == usuarioId && !n.Leida)
                .CountAsync();
        }
        public async Task<Notificacion?> ObtenerUltimaNotificacionNoLeidaAsync(int usuarioId)
        {
            return await _context.Notificacion
                .Where(n => n.UsuarioId == usuarioId && !n.Leida)
                .OrderByDescending(n => n.FechaCreacion)
                .FirstOrDefaultAsync();
        }
    }
}

