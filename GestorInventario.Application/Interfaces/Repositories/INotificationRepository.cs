using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface INotificationRepository
    {
        Task<OperationResult<string>> CrearNotificacionAsync(Notificacion notificacion);
        IQueryable<Notificacion> ObtenerNotificaciones(int usuarioId);
        Task<OperationResult<string>> MarcarNotificacionComoLeidaAsync(int id, int usuarioId);
        Task<OperationResult<string>> MarcarTodasNotificacionesComoLeidasAsync(int usuarioId);
        Task<int> EliminarNotificacionesAntiguasAsync(DateTime cutoff);
        Task<int> ContarNoLeidasAsync(int usuarioId);
        Task<Notificacion?> ObtenerUltimaNotificacionNoLeidaAsync(int usuarioId);
    }
}
