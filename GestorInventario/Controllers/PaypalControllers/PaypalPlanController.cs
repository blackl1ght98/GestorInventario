
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Paypal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;


namespace GestorInventario.Controllers.PaypalControllers
{
    [Authorize]
    public class PaypalPlanController : Controller
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaypalSubscriptionService _paypalSubscriptionService;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<PaypalPlanController> _logger;
        private readonly ISyncService _syncService;
        private readonly IPlanService _planService;

        public PaypalPlanController(
            IUnitOfWork unitOfWork,
            IPolicyExecutor policyExecutor,
            IPaypalSubscriptionService paypalSubscriptionService,
            IPlanService planService,
            IPaginationService paginationService,
            ILogger<PaypalPlanController> logger,
            ISyncService sync
        )
        {
            _unitOfWork = unitOfWork;
            _policyExecutor = policyExecutor;
            _paypalSubscriptionService = paypalSubscriptionService;
            _paginationService = paginationService;
            _logger = logger;
            _syncService = sync;
            _planService = planService;
        }


        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActualizarPrecioPlan([FromBody] UpdatePlanPriceRequestDto request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    return BadRequest(new { success = false, errorMessage = string.Join("; ", errors) });
                }
                var result = await _planService.ActualizarPrecioPlanAsync(request);
                if (result.Success)
                {
                    TempData["SuccessMessage"] = result.Message;
                    return Ok(new { success = true, message = result.Message });
                }
                return BadRequest(result.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar el precio del plan");
                return StatusCode(500,
                    new { success = false, errorMessage = "Error al actualizar el precio del plan. Inténtalo de nuevo más tarde." });
            }
        }
    

    [HttpGet]
        [Authorize]
        public async Task<IActionResult> MostrarPlanes([FromQuery] Paginacion paginacion)
        {
            try
            {
                var queryable = _unitOfWork.PaypalRepository.ObtenerPlanes()
                    .OrderByDescending(s => s.PaypalPlanId)
                    .Select(p => p.ToPlanProjection());

              

                var monedas = await _policyExecutor.ExecutePolicyAsync(() =>
                    _unitOfWork.CarritoRepository.ObtenerMonedasAsync());
                var conteosSuscriptores = await _policyExecutor.ExecutePolicyAsync(() =>
                    _unitOfWork.PaypalRepository.ObtenerConteoUsuariosSuscritosPorPlanAsync());
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    queryable,
                    paginacion,
                    p => new PlanViewModel
                    {
                        Id = p.Id,
                        Billing_cycles = p.Billing_cycles,
                        productId = p.productId,
                        CurrencyCode = p.CurrencyCode,
                        Description = p.Description,
                        Name = p.Name,
                        Status = p.Status,
                        NumeroUsuarioSubscritos = conteosSuscriptores.GetValueOrDefault(p.Id)
                    });
               

                ViewBag.Monedas = new SelectList(
                    monedas,
                    "Codigo",
                    "Codigo"
                );

                return View(viewModel);
            }
            catch (Exception ex)
            {
                TempData["ConnectionError"] = "Error al obtener los planes de suscripción. Intenta de nuevo más tarde.";
                _logger.LogError(ex, "Error al obtener los planes de suscripción para la página {Pagina}",
                    paginacion.Pagina);
                return RedirectToAction("Error", "Home");
            }
        }

        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> SincronizarPagina(int pagina)
        {
            var result = await _syncService.SyncPlansFromPayPalAsync(pagina);

            if (!result.Success)
                return Json(new { success = false, message = result.Message });

            return Json(new
            {
                success = true,
                message = result.Message,
                actualizados = result.Data
            });
        }

        [Authorize(Policy = "EsAdministrador")]
        //Metodo que obtiene los datos necesarios antes de crear el product al que se suscribira
        public async Task<IActionResult> CrearProductoYPlan()
        {
            var monedas = await _policyExecutor.ExecutePolicyAsync(() => _unitOfWork.CarritoRepository.ObtenerMonedasAsync());

            var model = new PayPalProductPlanViewModel();
            ViewData["Moneda"] = new SelectList(monedas, "Codigo", "Codigo");
            // Obtener las categorías desde la enumeración y asignarlas al modelo
            model.Categories = _unitOfWork.PaypalRepository.ObtenerCategorias();

            return View(model);
        }

        //Metodo que crea el product  y plan al que se suscribira el usuario

        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> CrearProductoYPlan(PayPalProductPlanViewModel model, string monedaSeleccionada)
        {
            CultureHelper.SetInvariantCulture();

            var monedas = await _policyExecutor.ExecutePolicyAsync(() => _unitOfWork.CarritoRepository.ObtenerMonedasAsync());


            ViewData["Moneda"] = new SelectList(monedas, "Codigo", "Codigo", monedaSeleccionada);
            model.Categories = _unitOfWork.PaypalRepository.ObtenerCategorias();
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            try
            {
                var finalResult = await _paypalSubscriptionService.CreateProductAsync(
                        model.Name!,
                        model.Description!,
                        model.Type!,
                        model.Category!
                    ).BindAsync(async productId => await _paypalSubscriptionService.CreateSubscriptionPlanAsync(
                        productId,
                        model.PlanName!,
                        model.PlanDescription!,
                        model.Amount,
                        monedaSeleccionada,
                        model.IntervalUnit,
                        model.HasTrialPeriod ? model.TrialPeriodDays : 0,
                        model.HasTrialPeriod ? model.TrialAmount : 0.00m
                    )).BindAsync(async planId => await _paypalSubscriptionService.ObtenerDetallesPlanAsync(planId))
                    .BindAsync(async detallesPlan =>
                        await _planService.GuardarDetallesPlanAsync(detallesPlan!.Id!, detallesPlan!));

                if (!finalResult.Success)
                {
                    TempData["ErrorMessage"] = finalResult.Message;
                    return View(model);
                }

                return RedirectToAction("MostrarProductos", "PaypalProduct");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al crear product/plan");
            
                return View(model);
            }
        }

        //Metodo para desactivar el plan
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> DesactivarPlan(string id)
        {
            try
            {
                var activeSubscriptions = await _unitOfWork.PaypalRepository.ObtenerSuscripcionesActivasAsync(id);
                var userSubscriptions = await _unitOfWork.PaypalRepository.ObtenerUsuariosSuscritosAlPlanAsync(id);
                if (activeSubscriptions.Any() || userSubscriptions.Any())
                {
                    TempData["ErrorMessage"] = "No se puede desactivar el plan hay subscriptores activos";
                    return RedirectToAction(nameof(MostrarPlanes));
                }

                var result = await _paypalSubscriptionService.DesactivarPlanAsync(id);
                if (!result.Success)
                {
                    TempData["ErrorMessage"] = result.Message;
                    return RedirectToAction(nameof(MostrarPlanes));
                }
                await _planService.ActualizarEstadoPlanAsync(result.Data.planId, result.Data.planStatus);

                return RedirectToAction(nameof(MostrarPlanes), new { mensaje = result.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al desactivar el plan");
                return StatusCode(500, "Error al desactivar el plan. Inténtalo de nuevo más tarde.");
            }
        }

        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> ActivarPlan(string id)
        {
            try
            {
                var activatePlan = await _paypalSubscriptionService.ActivarPlanAsync(id);
                if (activatePlan.Success)
                {
                    await _planService.ActualizarEstadoPlanAsync(activatePlan.Data.planId, activatePlan.Data.planStatus);
                }

                return RedirectToAction(nameof(MostrarPlanes), new { mensaje = activatePlan.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al activar el plan");
                return StatusCode(500, "Error al activar el plan. Inténtalo de nuevo más tarde.");
            }
        }
    }
}