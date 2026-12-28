using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Projections;

using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Paypal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Controllers.PaypalControllers
{
    public class PaypalProductController : Controller
    {
        private readonly ILogger<PaypalProductController> _logger;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaypalSubscriptionService _paypalSubscriptionService;
        private readonly IPaginationService _paginationService;

        public PaypalProductController(
            ILogger<PaypalProductController> logger,
            IPolicyExecutor policyExecutor,
            IPaginationService paginationService,
            IPaypalSubscriptionService paypalSubscriptionService
        )
        {
            _paypalSubscriptionService = paypalSubscriptionService;
            _policyExecutor = policyExecutor;
            _logger = logger;
            _paginationService = paginationService;
        }
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> MostrarProductos([FromQuery] Paginacion paginacion)
        {
            try
            {
                // Obtener productos de PayPal (ya viene en memoria desde la API)
                var result = await _policyExecutor.ExecutePolicyAsync(() =>
                    _paypalSubscriptionService.GetProductsAsync(paginacion.Pagina, paginacion.CantidadAMostrar));

                if (!result.Success)
                {
                    _logger.LogWarning("Error al obtener productos de PayPal: {Message}", result.Message);
                    TempData["ErrorMessage"] = result.Message ?? "No se pudieron obtener los productos de PayPal.";
                    return RedirectToAction("Index", "Home");
                }
                
                var page = result.Unwrap();

                // La lista ya viene paginada de PayPal: se pasa su HasNextPage real
                // para que la UI no muestre "Siguiente" en la última página.
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    page.Products,
                    paginacion,
                    p => p.ToProjection(),
                    page.HasNextPage);

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los productos de PayPal");
                return RedirectToAction("Error", "Home");
            }
        }

        [Authorize(Policy = "EsAdministrador")]
        public IActionResult EditarProductoPaypal()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarProductoPaypal(string id, EditProductPaypal model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                  var editar =  await _paypalSubscriptionService.EditarProductoAsync(id, model.Name, model.Description);
                  if (!editar.Success)
                  {
                      TempData["ErrorMessage"] = editar.Message;
                      return RedirectToAction(nameof(EditarProductoPaypal));
                  }
                  return RedirectToAction(nameof(MostrarProductos));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al editar el producto PayPal {Id}", id);
                    return StatusCode(500, "Error al editar el producto. Inténtalo de nuevo más tarde.");
                }
            }

            return View(model);
        }
    }
}