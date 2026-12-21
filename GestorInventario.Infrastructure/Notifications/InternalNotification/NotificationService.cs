using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.enums.Notification;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Infrastructure.Notifications.InternalNotification
{
    public class NotificationService: INotificationService
    {
        private readonly INotificationRepository _notificacion;
        private readonly ICurrentUserAccessor  _currentUserAccessor;

        public NotificationService(INotificationRepository notificacion,ICurrentUserAccessor  currentUserAccessor)
        {
            _notificacion = notificacion;
            _currentUserAccessor = currentUserAccessor;
            
        }
        
        public async Task<OperationResult<string>> CrearNotificacionAsync(string titulo, string mensaje, TipoNotificacion tipo)
        {
            
            var notificacion = new Notificacion
            {
                UsuarioId= _currentUserAccessor.GetCurrentUserId(),
                Titulo=titulo,
                Mensaje=mensaje,
                Tipo= tipo.ToString(),
                Leida=false,
                FechaCreacion=DateTime.UtcNow
            };
            var resultado = await _notificacion.CrearNotificacionAsync(notificacion);
            return resultado.Success
                ? OperationResult<string>.Ok("Notificacion creada con exito")
                : OperationResult<string>.Fail(resultado.Message);
        }
    }
}
