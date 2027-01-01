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
    /// Portal del proveedor (modelo A): el proveedor consulta las ordenes
    /// de compra dirigidas a su empresa. La identidad sale del vinculo ya
    /// existente Proveedores.IdUsuario y el alcance SIEMPRE se resuelve en
    /// servidor desde el id de sesion — el portal no confía en ningún id de
    /// proveedor ni de orden que venga de la petición (anti-IDOR).
    ///
    /// Solo lectura: crear, editar y cancelar son del personal interno
    /// (su controlador llegará con la ronda 2/3 de gestión interna).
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
                return Forbid(); // la autenticación por cookies redirige a AccessDeniedPath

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

            // El servicio/repositorio filtran por el usuario de sesión: pedir
            // una orden de otro proveedor devuelve Fail -> NotFound.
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

            // La propiedad de la orden la valida el servicio (query
            // anti-IDOR acotada al proveedor del usuario de sesion).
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
