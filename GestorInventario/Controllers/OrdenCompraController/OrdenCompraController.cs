using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Extensions;
using GestorInventario.Mappers;
using GestorInventario.ViewModels.OrdenCompra;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Controllers.OrdenCompraController
{
    /// <summary>
    /// Gestión interna de órdenes de compra: listado con filtros, creación
    /// con líneas dinámicas, recepción atómica (stock + coste medio
    /// ponderado), cancelación e hilo de mensajes. Acceso restringido a
    /// administradores mediante la política EsAdministrador; el proveedor
    /// gestiona sus propias órdenes desde PortalProveedorController.
    /// </summary>
    [Authorize(Policy = "EsAdministrador")]
    public class OrdenCompraController : Controller
    {
        private readonly IOrdenCompraService _ordenCompraService;
        private readonly IProductRepository _productRepository;
        private readonly ICurrentUserAccessor _currentUser;

        public OrdenCompraController(
            IOrdenCompraService ordenCompraService,
            IProductRepository productRepository,
            ICurrentUserAccessor currentUser)
        {
            _ordenCompraService = ordenCompraService;
            _productRepository = productRepository;
            _currentUser = currentUser;
        }

        // GET: /OrdenCompra
        public async Task<IActionResult> Index(int? idProveedor, string? estado)
        {
            await CargarOpcionesAsync();
            var resultado = await _ordenCompraService.ObtenerOrdenesCompraAsync(idProveedor, estado);
            ViewData["Estado"] = estado;
            ViewData["IdProveedor"] = idProveedor?.ToString();
            var ordenes = resultado.Success ? resultado.Data! : new List<OrdenCompraDetalleDto>();
            return View(ordenes.Select(o => o.ToListaViewModel()).ToList());
        }

        // GET: /OrdenCompra/Crear
        public async Task<IActionResult> Crear()
        {
            await CargarOpcionesAsync();
            return View();
        }

        // POST: /OrdenCompra/Crear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(CrearOrdenCompraDto dto)
        {
            var resultado = await _ordenCompraService.CrearOrdenCompraAsync(dto);
            if (resultado.Success)
            {
                TempData["SuccessMessage"] = $"Orden {resultado.Data!.NumeroOrden} creada correctamente.";
                return RedirectToAction(nameof(Detalle), new { id = resultado.Data.Id });
            }

            await CargarOpcionesAsync();
            TempData["ErrorMessage"] = resultado.Message;
            return View(dto);
        }

        // GET: /OrdenCompra/Detalle/5
        public async Task<IActionResult> Detalle(int id)
        {
            var resultado = await _ordenCompraService.ObtenerOrdenDetalleAsync(id);
            if (!resultado.Success || resultado.Data is null)
                return NotFound();

            return View(resultado.Data.ToDetalleViewModel());
        }

        // POST: /OrdenCompra/Recibir/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Recibir(int id, List<LineaRecibidaDto> recepciones)
        {
            var resultado = await _ordenCompraService.RecibirOrdenCompraAsync(id, recepciones);
            if (resultado.Success)
                TempData["SuccessMessage"] = resultado.Message;
            else
                TempData["ErrorMessage"] = resultado.Message;

            return RedirectToAction(nameof(Detalle), new { id });
        }

        // POST: /OrdenCompra/Cancelar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int id)
        {
            var resultado = await _ordenCompraService.CancelarOrdenAsync(id);
            if (resultado.Success)
                TempData["SuccessMessage"] = resultado.Message;
            else
                TempData["ErrorMessage"] = resultado.Message;

            return RedirectToAction(nameof(Detalle), new { id });
        }

        // POST: /OrdenCompra/Comentar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Comentar(int id, string texto)
        {
            var idUsuario = _currentUser.GetCurrentUserId();
     
            var resultado = await _ordenCompraService.AgregarMensajeAsync(id, idUsuario, texto, esProveedor: false);
            TempData[resultado.Success ? "SuccessMessage" : "ErrorMessage"] = resultado.Message;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        private async Task CargarOpcionesAsync()
        {
            var proveedores = await _productRepository.ObtenerProveedoresAsync();
            var productos = await _productRepository.ObtenerTodosLosProductos().ToListAsync();

            ViewBag.Proveedores = proveedores.ToSelectList(
                p => p.Id, p => p.NombreProveedor, placeholder: "Seleccione un proveedor...");
            // El stock actual se muestra en el selector para facilitar la decisión de compra.
            ViewBag.Productos = productos.ToSelectList(
                p => p.Id, p => $"{p.NombreProducto} (stock: {p.Cantidad})", placeholder: "Seleccione un producto...");
        }
    }
}
