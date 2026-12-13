using GestorInventario.Application.DTOS.Notification;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Notification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Controllers.NotificationController
{
    public class NotificationController : Controller
    {
        private readonly INotificationRepository _notificationRepository;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(INotificationRepository notificationRepository, ICurrentUserAccessor currentUserAccessor, IPolicyExecutor policyExecutor, IPaginationService pagination, ILogger<NotificationController> logger)
        {
            _notificationRepository = notificationRepository;
            _currentUserAccessor = currentUserAccessor;
            _policyExecutor = policyExecutor;
            _paginationService = pagination;
            _logger = logger;
        }

        public async Task<IActionResult> Index(Paginacion paginacion) =>
            View(await ObtenerViewmodelAsync(paginacion));

        public async Task<IActionResult> NotificationUser(Paginacion paginacion)
        {
            try
            {
                return PartialView("_NotificacionesDropdown", await ObtenerViewmodelAsync(paginacion));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al cargar las notificaciones del usuario");
                return RedirectToAction("Error", "Home");
            }
        }

        private async Task<NotificationViewmodel> ObtenerViewmodelAsync(Paginacion paginacion)
        {
            int usuarioId = _currentUserAccessor.GetCurrentUserId();
            var queryable = _policyExecutor.ExecutePolicy(() =>
                _notificationRepository.ObtenerNotificaciones(usuarioId));
            var paginationResult = await _policyExecutor.ExecutePolicyAsync(() =>
                _paginationService.PaginarAsync(queryable, paginacion));

            return new NotificationViewmodel
            {
                Notificaciones = paginationResult.Items.Select(n => new NotificationDtoViewmodel
                {
                    Id = n.Id,
                    Leida = n.Leida,
                    FechaCreacion = n.FechaCreacion,
                    Mensaje = n.Mensaje,
                    Tipo = n.Tipo,
                    Titulo = n.Titulo
                }).ToList(),
                Paginas = paginationResult.Paginas.ToList(),
                PaginaActual = paginationResult.PaginaActual,
                TotalPaginas = paginationResult.TotalPaginas
            };
        }
        [HttpPost]
        public async Task<IActionResult> MarcarLeida(int id)
        {
                 
            var result = await _policyExecutor.ExecutePolicyAsync(() => _notificationRepository.MarcarNotificacionComoLeida(id));
            if (result.Success)
            {
                return RedirectToAction(nameof(Index));
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction("Error","Home");
            }
        }
        [HttpPost]
        public async Task<IActionResult> MarcarTodasLeidas()
        {
            int usuarioId = _currentUserAccessor.GetCurrentUserId();

            var result = await _policyExecutor.ExecutePolicyAsync(() =>
                _notificationRepository.MarcarTodasNotificacionesComoLeidas(usuarioId));

            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index));
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
                return RedirectToAction("Error", "Home");
            }
        }
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ObtenerConteoNoLeidas()
        {
            int count = await _notificationRepository.ContarNoLeidasAsync(_currentUserAccessor.GetCurrentUserId());
            return Json(new { count });
        }
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ObtenerUltimaNoLeida()
        {
            try
            {
                int usuarioId = _currentUserAccessor.GetCurrentUserId();
                var ultima = await _notificationRepository.ObtenerUltimaNotificacionNoLeidaAsync(usuarioId);

                if (ultima == null) return Json(null);

                return Json(new {
                    titulo = ultima.Titulo,
                    mensaje = ultima.Mensaje,
                    tipo = ultima.Tipo
                });
            }
            catch (Exception ex)
            {
                
                return Json(null);
            }
        }
    }
}
