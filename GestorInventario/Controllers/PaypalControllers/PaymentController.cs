using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.enums.Notification;
using GestorInventario.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace GestorInventario.Controllers.PaypalControllers
{
    public class PaymentController : Controller
    {
        private readonly ILogger<PaymentController> _logger;
        private readonly IPaypalOrderService _paypalOrderService;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IOrderService _pedidoService;
        private readonly IPaymentService _paymentService;
        private readonly IPaypalRepository _paypalRepository;
        private readonly INotificationService _notificationService;
        private readonly IOrderRepository _orderRepository;
        public PaymentController(
            ILogger<PaymentController> logger,
            IPolicyExecutor policyExecutor,
            IPaypalOrderService paypalOrderService,
            IOrderService pedidoService,
            IPaymentService paymentService,
            IPaypalRepository paypalRepository,
            INotificationService notificationService,
            IOrderRepository orderRepository)
        {
            _logger = logger;
            _policyExecutor = policyExecutor;
            _paypalOrderService = paypalOrderService;
            _pedidoService = pedidoService;
            _paymentService = paymentService;
            _paypalRepository = paypalRepository;
            _notificationService = notificationService;
            _orderRepository = orderRepository;
        }

        public async Task<IActionResult> Success(string token)
        {
            try
            {
                var paymentId = token ?? string.Empty;
                var finalResult = await _paypalOrderService.CapturarPagoAsync(paymentId);
                if (!finalResult.Success)
                {
                    _logger.LogError("Error al capturar el pago {PaymentId}: {Message}",
                        paymentId, finalResult.Message);
                    return RedirectToAction("Error", "Home");
                }

                var pago = finalResult.Unwrap();
                var captureId = pago?.Captures?
                    .FirstOrDefault()?.CaptureId;
                var amount = pago.Captures.FirstOrDefault()?.Amount;
                var currency = pago.Captures.FirstOrDefault()?.Currency;
               
            
                var captured = new PaymentCapturedDto
                {
                    CaptureId = captureId,
                    Total = (decimal)amount,
                    Currency = currency,
                };
                //---------------------------------------------
                var registro = await _pedidoService.RegistrarCapturaYMarcarPedidoPagadoAsync(captured, paymentId);
                if (!registro.Success)
                {
                    _logger.LogError("No se pudo registrar la captura del pago {PaymentId}: {Message}",
                        paymentId, registro.Message);
                    return RedirectToAction("Error", "Home");
                }
                //-----------------------------------------------

                // Tras registrar la captura, sincronizamos los datos reales con PayPal.
                // El pedidoId se resuelve desde BD en la acción de sincronización.
                return RedirectToAction(nameof(Sincronizar), new { paymentId = paymentId });
            }
            catch (Exception ex)
            {
               
                _logger.LogError(ex, "Error al realizar el pago");
                return RedirectToAction("Error", "Home");
            }
        }

        [Authorize]
        public async Task<IActionResult> ReintentarPago(int pedidoId)
        {
            CultureHelper.SetInvariantCulture();
            try
            {
                var resultado =
                    await _policyExecutor.ExecutePolicyAsync(() => _paymentService.ReintentarPago(pedidoId));
                if (resultado.Success)
                {
                    return Redirect(resultado.Data);
                }
                else
                {
                    _logger.LogWarning("PayPal no devolvió URL de aprobación para el pedido {PedidoId}", pedidoId);
                    return RedirectToAction("Index", "Home");
                }
            }
            catch (Exception ex)
            {
               
                _logger.LogError(ex, "Error al realizar el checkout");
                return RedirectToAction("Error", "Home");
            }
        }

        [Authorize]
        public async Task<IActionResult> Cancel()
        {
            return RedirectToAction("Index", "Productos");
        }

        [Authorize]
        public async Task<IActionResult> Sincronizar(string paymentId, int pedidoId = 0)
        {
            var resultado = await EjecutarSincronizacionAsync(paymentId, pedidoId);
            if (!resultado.Success)
                TempData["ErrorMessage"] = resultado.Message;

            return RedirectToAction("Index", "Pedidos");
        }

        [Authorize]
        public async Task<IActionResult> SincronizarJs(string paymentId, int pedidoId = 0)
        {
            var result = await EjecutarSincronizacionAsync(paymentId, pedidoId);

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new { success = true, message = result.Message });
        }

        private async Task<OperationResult<string>> EjecutarSincronizacionAsync(
            string paymentId, int pedidoId = 0)
        {
            if (string.IsNullOrWhiteSpace(paymentId))
            {
                _logger.LogWarning(
                    "Sincronización omitida: PaymentId vacío para el pedido {PedidoId}", pedidoId);
                return OperationResult<string>.Fail("PaymentId no disponible para sincronizar");
            }

            if (pedidoId <= 0)
            {
                var pedidoResuelto = await _orderRepository.ObtenerPedidoIdPorPaymentIdAsync(paymentId);
                if (pedidoResuelto is null or <= 0)
                {
                    _logger.LogWarning("Sincronización omitida: no se resolvió el pedido de {PaymentId}", paymentId);
                    return OperationResult<string>.Fail("No se pudo resolver el pedido del pago");
                }
                pedidoId = pedidoResuelto.Value;
            }

            try
            {
                var result = await _pedidoService.SincronizarDetallePagoAsync(paymentId, pedidoId);

                if (!result.Success )
                {
                    _logger.LogError("Sincronización fallida para pago {PaymentId}: {Message}",
                        paymentId, result.Message);
                    return OperationResult<string>.Fail(result.Message);
                }
                else
                {
                    _logger.LogInformation("Sincronización completada para pago {PaymentId}", paymentId);
                    await _notificationService.CrearNotificacion(
                         "Sincronizacion completada", "Sincronizacion completada con exito",
                        TipoNotificacion.Info);
                }

                return OperationResult<string>.Ok("Sincronización completada");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Excepción al sincronizar el pago {PaymentId}", paymentId);
                return OperationResult<string>.Fail("Error procesando la sincronización");
            }
        }


        [Authorize]
        public async Task<IActionResult> DetallesPagoEjecutado(string paymentId)
        {
            var paypalDetail = await _paypalRepository.ObtenerDetallePagoPorId(paymentId);

            if (paypalDetail == null)
            {
                _logger.LogWarning("No se encontró el detalle de pago {PaymentId} en BD", paymentId);
                return RedirectToAction("Error", "Home");
            }

            var viewModel = PayPalPaymentMapper.ToViewModel(paypalDetail);
            return View(viewModel);
        }
    }
}