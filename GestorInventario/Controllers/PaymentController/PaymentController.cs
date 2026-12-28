using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.enums.Notification;
using GestorInventario.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Controllers.PaymentController
{
    public class PaymentController : Controller
    {
        private readonly ILogger<PaymentController> _logger;
        private readonly IPaypalOrderService _paypalOrderService;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPedidoService _pedidoService;
        private readonly IPaymentService _paymentService;
        private readonly IPaypalRepository _paypalRepository;
        private readonly INotificationService _notificationService;
        private readonly IPedidoRepository _pedidoRepository;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        public PaymentController(
            ILogger<PaymentController> logger,
            IPolicyExecutor policyExecutor,
            IPaypalOrderService paypalOrderService,
            IPedidoService pedidoService,
            IPaymentService paymentService,
            IPaypalRepository paypalRepository,
            INotificationService notificationService,
            IPedidoRepository pedidoRepository,
            ICurrentUserAccessor currentUserAccessor)
        {
            _logger = logger;
            _policyExecutor = policyExecutor;
            _paypalOrderService = paypalOrderService;
            _pedidoService = pedidoService;
            _paymentService = paymentService;
            _paypalRepository = paypalRepository;
            _notificationService = notificationService;
            _pedidoRepository = pedidoRepository;
            _currentUserAccessor = currentUserAccessor;
        }

        [Authorize]
        public async Task<IActionResult> Success(string token)
        {
            try
            {
                // 1/4. Validar el paymentId recibido en el token de retorno.
                var paymentId = token ?? string.Empty;
                if (string.IsNullOrWhiteSpace(paymentId))
                {
                    _logger.LogError("Success recibido sin paymentId (token vacío).");
                    return RedirectToAction("Error", "Home");
                }

                // 2/4. Capturar el pago en PayPal (POST v2/checkout/orders/{paymentId}/capture).
                var finalResult = await _paypalOrderService.CapturarPagoAsync(paymentId);
                if (!finalResult.Success)
                {
                    _logger.LogError("Error al capturar el pago {PaymentId}: {Message}",
                        paymentId, finalResult.Message);
                    return RedirectToAction("Error", "Home");
                }

                // 3/4. Validar la captura devuelta por PayPal antes de construir el DTO.
                var pago = finalResult.Unwrap();
                var captura = pago.Captures?.FirstOrDefault();
                if (captura is null || string.IsNullOrWhiteSpace(captura.CaptureId) ||
                    string.IsNullOrWhiteSpace(captura.Currency))
                {
                    _logger.LogError(
                        "PayPal no devolvió una captura válida para el pago {PaymentId}", paymentId);
                    return RedirectToAction("Error", "Home");
                }
               
            
                var captured = new PaymentCapturedDto
                {
                    CaptureId = captura.CaptureId,
                    Total = captura.Amount,
                    Currency = captura.Currency,
                };

                // 4/4. Registrar datos mínimos y derivar a la sincronización completa
                //      (GET v2/checkout/orders/{paymentId} en SincronizarDetallePagoAsync).
                var registro = await _pedidoService.RegistrarCapturaYMarcarPedidoPagadoAsync(captured, paymentId);
                if (!registro.Success)
                {
                    _logger.LogError("No se pudo registrar la captura del pago {PaymentId}: {Message}",
                        paymentId, registro.Message);
                    return RedirectToAction("Error", "Home");
                }
            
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

            if (!await EsPedidoDelUsuarioOAdminAsync(pedidoId))
            {
                _logger.LogWarning("ReintentarPago rechazado: el pedido {PedidoId} no pertenece al usuario actual", pedidoId);
                return RedirectToAction("Error", "Home");
            }

            try
            {
                var resultado =
                    await _policyExecutor.ExecutePolicyAsync(() => _paymentService.ReintentarPagoAsync(pedidoId));
                if (resultado.Success)
                {
                    return Redirect(resultado.Data!);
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
        public async Task<IActionResult> Sincronizar(string paymentId)
        {
            var resultado = await EjecutarSincronizacionAsync(paymentId);
            if (!resultado.Success)
                TempData["ErrorMessage"] = resultado.Message;

            return RedirectToAction("Index", "Pedidos");
        }

        [Authorize]
        public async Task<IActionResult> SincronizarJs(string paymentId)
        {
            var result = await EjecutarSincronizacionAsync(paymentId);

            if (!result.Success)
                return BadRequest(new { success = false, message = result.Message });

            return Ok(new { success = true, message = result.Message });
        }

        private async Task<OperationResult<string>> EjecutarSincronizacionAsync(
            string paymentId)
        {
            if (string.IsNullOrWhiteSpace(paymentId))
            {
              
                return OperationResult<string>.Fail("PaymentId no disponible para sincronizar");
            }

           
                var pedidoId = await _pedidoRepository.ObtenerPedidoIdPorPaymentIdAsync(paymentId);
                if (pedidoId is null or <= 0)
                {
                    _logger.LogWarning("Sincronización omitida: no se resolvió el pedido de {PaymentId}", paymentId);
                    return OperationResult<string>.Fail("No se pudo resolver el pedido del pago");
                }

                if (!await EsPedidoDelUsuarioOAdminAsync(pedidoId.Value))
                {
                    _logger.LogWarning("Sincronización rechazada: el pedido del pago {PaymentId} no pertenece al usuario actual", paymentId);
                    return OperationResult<string>.Fail("No tienes permiso para sincronizar este pago");
                }
             

            try
            {
                var result = await _pedidoService.SincronizarDetallePagoAsync(paymentId, pedidoId.Value);

                if (!result.Success )
                {
                    _logger.LogError("Sincronización fallida para pago {PaymentId}: {Message}",
                        paymentId, result.Message);
                    return OperationResult<string>.Fail(result.Message);
                }
                else
                {
                    _logger.LogInformation("Sincronización completada para pago {PaymentId}", paymentId);
                    await _notificationService.CrearNotificacionAsync(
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
            var paypalDetail = await _paypalRepository.ObtenerDetallePagoPorIdAsync(paymentId);

            if (paypalDetail == null)
            {
                _logger.LogWarning("No se encontró el detalle de pago {PaymentId} en BD", paymentId);
                return RedirectToAction("Error", "Home");
            }

            if (!await EsPagoDelUsuarioOAdminAsync(paymentId))
            {
                _logger.LogWarning("Acceso denegado al detalle del pago {PaymentId}: no pertenece al usuario actual", paymentId);
                return RedirectToAction("Error", "Home");
            }

            var viewModel = PayPalPaymentMapper.ToViewModel(paypalDetail);
            return View(viewModel);
        }

        private async Task<bool> EsPedidoDelUsuarioOAdminAsync(int pedidoId)
        {
            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
            if (pedido is null) return false;

            return pedido.IdUsuario == _currentUserAccessor.GetCurrentUserId()
                || _currentUserAccessor.IsAdmin();
        }

        private async Task<bool> EsPagoDelUsuarioOAdminAsync(string paymentId)
        {
            var pedidoId = await _pedidoRepository.ObtenerPedidoIdPorPaymentIdAsync(paymentId);
            if (pedidoId is null or <= 0) return false;

            return await EsPedidoDelUsuarioOAdminAsync(pedidoId.Value);
        }
    }
}