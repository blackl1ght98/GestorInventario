using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.Controllers.PedidosControllers
{
    public class FacturasController : Controller
    {
        private readonly IPdfService _pdfService;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IEmailService _emailService;
        private readonly ILogger<FacturasController> _logger;
        private readonly IPedidoRepository _pedidoRepository;

        public FacturasController(IPdfService pdfService, ICurrentUserAccessor currentUserAccessor,
            IEmailService emailService, ILogger<FacturasController> logger, IPedidoRepository pedidoRepository)
        {
            _pdfService = pdfService;
            _currentUserAccessor = currentUserAccessor;
            _emailService = emailService;
            _logger = logger;
            _pedidoRepository = pedidoRepository;
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> DownloadInvoice(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                _logger.LogWarning("Descarga de factura rechazada: id inválido");
                return RedirectToAction("Error", "Home");
            }

            if (!await EsFacturaDelUsuarioOAdminAsync(id))
            {
                _logger.LogWarning("Descarga de factura rechazada: el pago {Id} no pertenece al usuario actual", id);
                TempData["ErrorMessage"] = "No tienes permiso para acceder a esta factura.";
                return RedirectToAction("Error", "Home");
            }

            var resultado = await _pdfService.GenerarFacturaPagoEjecutadoAsync(id);

            if (!resultado.Success)
            {
                TempData["ErrorMessage"] = resultado.Message ?? "No se pudo generar la factura.";
                return RedirectToAction("DetallesPagoEjecutado", "Payment", new { id });
            }

            var pdfBytes = resultado.Data!;
            var fileName = $"Factura_Pago_{id}.pdf";


            return File(pdfBytes, "application/pdf", fileName);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> SendInvoiceByEmail(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                _logger.LogWarning("Descarga de factura rechazada: id inválido");
                return RedirectToAction("Error", "Home");
            }

            if (!await EsFacturaDelUsuarioOAdminAsync(id))
            {
                _logger.LogWarning("Envío de factura rechazado: el pago {Id} no pertenece al usuario actual", id);
                TempData["ErrorMessage"] = "No tienes permiso para acceder a esta factura.";
                return RedirectToAction("Error", "Home");
            }

            // Obtener email del cliente       
            var emailDestinatario = _currentUserAccessor.GetCurrentUserEmail();

            if (string.IsNullOrEmpty(emailDestinatario))
            {
                TempData["ErrorMessage"] = "No se encontró email del cliente.";
                return RedirectToAction("DetallesPagoEjecutado", "Payment", new { id });
            }


            var emailDto = new EmailDto { ToEmail = emailDestinatario };
            var factura = await _emailService.SendInvoiceEmailAsync(emailDto, id);
            if (!factura.Success)
            {
                TempData["ErrorMessage"] = factura.Message;
                return  RedirectToAction("DetallesPagoEjecutado", "Payment", new { id });
            }

            TempData["SuccessMessage"] = "Factura enviada por email correctamente.";
            return RedirectToAction("Index", "Pedidos");
        }

        private async Task<bool> EsFacturaDelUsuarioOAdminAsync(string pagoId)
        {
            var pedidoId = await _pedidoRepository.ObtenerPedidoIdPorPaymentIdAsync(pagoId);
            if (pedidoId is null) return false;

            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId.Value);
            if (pedido is null) return false;

            return pedido.IdUsuario == _currentUserAccessor.GetCurrentUserId()
                || _currentUserAccessor.IsAdmin();
        }
    }
}