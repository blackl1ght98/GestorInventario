using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.Interfaces.BackgroundServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.Common;
using GestorInventario.Extensions;

using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Paypal;
using GestorInventario.ViewModels.Refunds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace GestorInventario.Controllers.RembolsoController
{
    public class RembolsoController : Controller
    {
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaypalRepository _paypalRepository;
        private readonly ILogger<RembolsoController> _logger;
        private readonly IPaginationService _paginationService;
        private readonly IRefundService _refundService;
        private readonly IBackgroundTaskQueue _background;

        

        public RembolsoController(
            IPolicyExecutor policyExecutor,
            IPaypalRepository paypalRepository,
            ILogger<RembolsoController> logger,
            IPaginationService paginationService,
            IRefundService refundService,
            IBackgroundTaskQueue provider
           )
        {
            _policyExecutor = policyExecutor;
            _paypalRepository = paypalRepository;
            _logger = logger;
            _paginationService = paginationService;
            _refundService = refundService;
            _background = provider;
          
        }

        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> Index(string buscar, [FromQuery] Paginacion paginacion)
        {
            try
            {
                var queryable =  _policyExecutor.ExecutePolicy(() => _paypalRepository.ObtenerRembolsos());
                if (!string.IsNullOrEmpty(buscar))
                {
                    queryable = queryable.Where(s => s.NumeroPedido.Contains(buscar));
                }
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    queryable,
                    paginacion,
                    r => new RefundViewmodel
                    {
                        Currency = r.Currency,
                        EmailCliente = r.EmailCliente,
                        EstadoRembolso = r.EstadoRembolso,
                        FechaRembolso = r.FechaRembolso,
                        Id = r.PedidoId,
                        NumeroPedido = r.NumeroPedido,
                        MotivoRembolso = r.MotivoRembolso,
                        NombreCliente = r.NombreCliente,
                        RembolsoCompletado = r.ReembolsoCompletado,
                        MontoRembolsado = r.MontoRembolsado,
                        RefundIdPaypal = r.RefundIdPayPal,
                        TipoRembolso = r.TipoRembolso,
                        UsuarioQueRegistro = r.UsuarioId
                    });
             
                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los datos del usuario");
                return RedirectToAction("Error", "Home");
            }
        }
       
        [HttpPost]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> RefundSale([FromBody] RefundTotalRequestDto request)
        {
            if (request == null || request.PedidoId <= 0)
                return BadRequest("Datos inválidos");

            try
            {
                var result = await _refundService.EjecutarReembolsoTotalAsync(request);
                if (!result.Success)
                    return BadRequest(new { success = false, errorMessage = result.Message });

                // Ok sin datos = reembolso ya completado: nada que notificar.
                var finalResult = result.Data;
                if (finalResult is null)
                    return Ok(new { success = true, message = "El pedido ya estaba reembolsado." });

                _background.Enqueue(async (sp, ct) =>
                {
                    var notificar = sp.GetRequiredService<IRefundNotification>();
                    await notificar.EnviarEmailNotificacionRembolsoAsync(
                        finalResult.PedidoId,
                        finalResult.DetallesIds,
                        finalResult.AmountRefunded,
                        "Reembolso Aprobado");
                });
                return Ok(new { success = true });
                
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado en refund pedido {PedidoId}", request.PedidoId);
                return StatusCode(500, new { success = false, message = "Error procesando reembolso" });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "EsAdministrador")]
        public async Task<IActionResult> RefundPartial([FromBody] RefundPartialDto request)
        {
            if (request is null || request.DetalleId <= 0 || string.IsNullOrWhiteSpace(request.Currency))
            {
                return Json(new { success = false, message = "Solicitud inválida." });
            }

            try
            {
                var resultado = await _refundService.RealizarRembolsoParcial(request);
                if (!resultado.Success)
                    return Json(new { success = false, message = "Ocurrio un error al realizar el rembolso" });

                var datos = resultado.Unwrap();
                var total = CalculadoraFiscal.CalcularPrecioConIva(datos.precioProducto);

                _background.Enqueue(async (sp, ct) =>
                {
                    var notificar = sp.GetRequiredService<IRefundNotification>();
                    await notificar.EnviarEmailNotificacionRembolsoAsync(
                        datos.pedidoId,
                        new[] { datos.detalleId },
                        total,
                        datos.motivo);
                });
                return Json(new { success = true, message = "rembolso realizado con exito" });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validación fallida en reembolso parcial pedido {PedidoId}", request.DetalleId);
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado en reembolso parcial pedido {PedidoId}", request.DetalleId);
                return Json(new
                {
                    success = false, message = "No se pudo realizar el reembolso. Intenta de nuevo o contacta soporte."
                });
            }
        }

        [Authorize]
        public IActionResult FormularioRembolso()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FormularioRembolso(RefundFormViewModel form)
        {
            try
            {
                var dto = new RefundFormDto
                {
                    NumeroPedido = form.NumeroPedido,
                    NombreCliente = form.NombreCliente,
                    EmailCliente = form.EmailCliente,
                    FechaRembolso = form.FechaRembolso,
                    MotivoRembolso = form.MotivoRembolso,
                };

                var refund = await _refundService.RefundFormAsync(dto);
                if (refund.Success && User.IsAdministrador() )
                {
                    return RedirectToAction("Index", "User");
                }
                return RedirectToAction("Index", "Pedido");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al procesar el reembolso");
                return StatusCode(500, "Ocurrió un error al procesar tu solicitud");
            }
        }
    }
}