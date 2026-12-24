using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Context;
using GestorInventario.Domain.enums.Notification;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Extensions;
using GestorInventario.Mappers;
using GestorInventario.Shared.Utilities.Pagination;
using GestorInventario.ViewModels.Orders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace GestorInventario.Controllers.PedidosControllers
{
    [Authorize]
    public class PedidosController : Controller
    {
        private readonly ILogger<PedidosController> _logger;
        private readonly IPedidoRepository _pedidoRepository;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IPaginationService _paginationService;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IPedidoService _pedidoService;
        private readonly INotificationService _notificationService;

        public PedidosController(
            ILogger<PedidosController> logger,
            IPaginationService pagination,
            ICurrentUserAccessor currentUser,
            IPedidoRepository pedidoRepository,
            IPolicyExecutor policyExecutor,
            IPedidoService pedidoService,
            INotificationService notificationService
        )
        {
            _logger = logger;
            _pedidoRepository = pedidoRepository;
            _policyExecutor = policyExecutor;
            _paginationService = pagination;
            _currentUserAccessor = currentUser;
            _pedidoService = pedidoService;
            _notificationService=notificationService;
        }

        [Authorize]
        public async Task<IActionResult> Index(string buscar, DateTime? fechaInicio, DateTime? fechaFin,
            [FromQuery] Paginacion paginacion)
        {
            try
            {
                var usuarioId = _currentUserAccessor.GetCurrentUserId();

                IQueryable<Pedidos> pedidos;
                if (User.IsAdministrador())
                {
                    pedidos = _policyExecutor.ExecutePolicy(() => _pedidoRepository.ObtenerPedidos());
                }
                else
                {
                    pedidos = _policyExecutor.ExecutePolicy(() => _pedidoRepository.ObtenerPedidoUsuario(usuarioId));
                }

                ViewData["Buscar"] = buscar;
                ViewData["FechaInicio"] = fechaInicio;
                ViewData["FechaFin"] = fechaFin;
                if (!string.IsNullOrEmpty(buscar))
                {
                    pedidos = pedidos.Where(p =>
                        p.NumeroPedido.Contains(buscar) || p.EstadoPedido.Contains(buscar) ||
                        p.IdUsuarioNavigation.NombreCompleto.Contains(buscar));
                }

                if (fechaInicio.HasValue && fechaFin.HasValue)
                {
                    pedidos = pedidos.Where(s => s.FechaPedido >= fechaInicio.Value && s.FechaPedido <= fechaFin.Value);
                }
                var carrier = GetCarrierFromEnum();
                var viewModel = await _paginationService.PaginarYMapearAsync(
                    pedidos,
                    paginacion,
                    p => new PedidoViewModel
                    {
                        Id = p.Id,
                        NumeroPedido = p.NumeroPedido,
                        EstadoPedido = p.EstadoPedido,
                        FechaPedido = p.FechaPedido,
                        NombreCompleto = p.IdUsuarioNavigation.NombreCompleto,
                        TrackingNumber = p.TrackingNumber,
                        Transportista = p.Transportista,
                        DetallePedidos = p.DetallePedido.ToList(),
                        PalPaymentCaptures = p.PayPalPaymentCaptures.ToList(),
                        EsCarrito = p.EsCarrito,
                        Currency = p.Currency,
                    },
                    new CarrierContext
                    {
                         Carrier = carrier,
                    });
                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener los pedidos");
                return RedirectToAction("Error", "Home");
            }
        }

        [Authorize]
        public async Task<IActionResult> DetallesPedido(int id)
        {
            try
            {
                var pedido = await _pedidoService.ObtenerDetallesPedidoAsync(id);
                if (pedido.Success)
                {
                    var result = pedido.Unwrap();
                    var viewmodel = result.ToViewModel();
                    return View(viewmodel);
                }

                if ( pedido.Message.Contains("El carrito"))
                {
                    await _notificationService.CrearNotificacionAsync("Carrito Vacio",
                        "No se puede mostrar el detalle porque el carrito está vacío.", TipoNotificacion.Error);
                  
                }
              
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener el detalle del pedido {PedidoId}", id);
                return RedirectToAction(nameof(Index));
            }
        }

        // Usuario o Admin cancela antes de envío
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> CancelarPedido([FromQuery] int pedidoId)
        {
            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
            if (pedido == null) return NotFound();

            // Solo se puede cancelar si no está enviado ni entregado
            if (pedido.EstadoPedido == EstadoPedido.Enviado.ToString()
                || pedido.EstadoPedido == EstadoPedido.Entregado.ToString())
                return BadRequest(new { success = false, errorMessage = "No se puede cancelar un pedido ya enviado" });
            if (pedido.EsCarrito)
            {
                return BadRequest(new {success=false,errorMessage = "No se puede cancelar un pedido que esta en el carrito"});
            }
            pedido.EstadoPedido = EstadoPedido.Cancelado.ToString();
           var actualizar= await _pedidoRepository.ActualizarPedidoAsync(pedido);
           if (!actualizar.Success)
           {
               return BadRequest(new { success = false, errorMessage = actualizar.Message});
           }
            return Ok(new { success = true, message = "Pedido cancelado correctamente" });
        }

        // Usuario confirma que recibió (o tracking automático)
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> ConfirmarEntrega(int pedidoId)
        {
            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
            if (pedido == null) return NotFound();

            if (pedido.EstadoPedido == EstadoPedido.Cancelado.ToString())
                return BadRequest(new { success = false, errorMessage = "No puedes confirmar la entrega de un pedido cancelado" });

            if (pedido.EstadoPedido == EstadoPedido.Carrito.ToString())
                return BadRequest(new { success = false, errorMessage = "No se puede confirmar la entrega de un carrito" });

            if (pedido.EstadoPedido != EstadoPedido.Enviado.ToString())
                return BadRequest("El pedido no está enviado");
            pedido.EstadoPedido = EstadoPedido.Entregado.ToString();
            await _pedidoRepository.ActualizarPedidoAsync(pedido);

            return Ok();
        }

        public List<string> GetCarrierFromEnum()
        {
            return Enum.GetNames(typeof(Carrier)).ToList();
        }
    }
}