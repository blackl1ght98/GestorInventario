using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.enums.OrdenCompra;
using GestorInventario.Mappers;
using GestorInventario.ViewModels.OrdenCompra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Controllers.PortalProveedorController
{
    /// <summary>
    /// Portal del proveedor: consulta de órdenes de compra, confirmación u
    /// observación de las mismas y hilo de mensajes con la tienda. La
    /// identidad se resuelve en servidor a partir de Proveedores.IdUsuario y
    /// la sesión activa, sin confiar en identificadores de la petición
    /// (protección anti-IDOR). La creación, recepción y cancelación
    /// corresponden al personal interno en OrdenCompraController.
    /// </summary>
    [Authorize]
    public class PortalProveedorController : Controller
    {
        private readonly IOrdenCompraService _ordenCompraService;
        private readonly ICurrentUserAccessor _currentUser;

        public PortalProveedorController(IOrdenCompraService ordenCompraService, ICurrentUserAccessor currentUser)
        {
            _ordenCompraService = ordenCompraService;
            _currentUser = currentUser;
        }

        // GET: /PortalProveedor
        public async Task<IActionResult> Index()
        {
            var idUsuario = _currentUser.GetCurrentUserId();
            if (!await _ordenCompraService.EsProveedorAsync(idUsuario))
                return Forbid(); // La autenticación por cookies redirige a AccessDeniedPath.

            var ordenes = await _ordenCompraService.ObtenerOrdenesPortalAsync(idUsuario);
            var lista = ordenes.Data?.Select(o => o.ToListaViewModel()).ToList()
                        ?? new List<OrdenCompraListaViewModel>();
            return View(lista);
        }

        // GET: /PortalProveedor/Detalle/5
        public async Task<IActionResult> Detalle(int id)
        {
            var idUsuario = _currentUser.GetCurrentUserId();
            if (!await _ordenCompraService.EsProveedorAsync(idUsuario))
                return Forbid();

            // El servicio y el repositorio filtran por el usuario de sesión:
            // solicitar una orden de otro proveedor devuelve Fail → NotFound.
            var resultado = await _ordenCompraService.ObtenerDetallePortalAsync(id, idUsuario);
            if (!resultado.Success || resultado.Data is null)
                return NotFound();

            return View(resultado.Data.ToDetalleViewModel());
        }

        // POST: /PortalProveedor/Responder/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Responder(int id, bool confirmar, string? comentario)
        {
            var idUsuario = _currentUser.GetCurrentUserId();
            var respuesta = confirmar
                ? TipoRespuestaProveedor.Confirmada
                : TipoRespuestaProveedor.Observada;

            // La propiedad de la orden se valida en el servicio mediante la
            // consulta anti-IDOR acotada al proveedor del usuario de sesión.
            var resultado = await _ordenCompraService.ResponderOrdenAsync(id, idUsuario, respuesta, comentario);
            TempData[resultado.Success ? "SuccessMessage" : "ErrorMessage"] = resultado.Message;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // POST: /PortalProveedor/Mensaje/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Mensaje(int id, string texto)
        {
            var idUsuario = _currentUser.GetCurrentUserId();
            var resultado = await _ordenCompraService.AgregarMensajeAsync(id, idUsuario, texto, esProveedor: true);
            TempData[resultado.Success ? "SuccessMessage" : "ErrorMessage"] = resultado.Message;
            return RedirectToAction(nameof(Detalle), new { id });
        }
    }
}
