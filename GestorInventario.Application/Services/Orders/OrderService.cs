using GestorInventario.Application.DTOS.Orders;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.Factories;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.Common;
using GestorInventario.Domain.enums.Pedido;

using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Orders;

public class OrderService : IOrderService
{
    private readonly ILogger<OrderService> _logger;
    private readonly IPaymentRepository _paymentRepository;
    private readonly IPaypalOrderService _paypalOrderService;
    private readonly IOrderRepository _orderRepository;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserRepository _userRepository;

    public OrderService(ILogger<OrderService> logger, IOrderRepository order,IUserRepository userRepository,
        IPaypalOrderService paypal, IPaymentRepository payment, ICurrentUserAccessor currentUserAccessor)
    {
        _logger = logger;
        _orderRepository = order;
        _paypalOrderService = paypal;
        _paymentRepository = payment;
        _currentUserAccessor = currentUserAccessor;
        _userRepository = userRepository;
    }

    public async Task<OperationResult<string>> EliminarPedido(int id)
    {
        var pedido = await _orderRepository.ObtenerPedidoParaEliminarAsync(id);
        if (pedido == null)
            return OperationResult<string>.Fail();

        // Para eliminar, el pedido tiene que estar en estado Carrito y no
        // tener capturas de PayPal. En cualquier otro caso no se toca nada.
        if (pedido.EstadoPedido == EstadoPedido.Carrito.ToString()
            && !pedido.PayPalPaymentCaptures.Any())
        {
            await _orderRepository.EliminarCarritoDevolviendoStockAsync(pedido);
            return OperationResult<string>.Ok("Carrito eliminado");
        }

        return OperationResult<string>.Fail("No se puede eliminar un order con historial");
    }

    public async Task<OperationResult<string>> SincronizarDetallePagoAsync(
        string id, int pedidoId)
    {
        var detallesPayPal = await _paypalOrderService.ObtenerDetallesPagoEjecutadoAsync(id);

        if (!detallesPayPal.Success)
            return OperationResult<string>.Fail(detallesPayPal.Message);

        var detalles = detallesPayPal.Unwrap();

        var detalleBD = await _paymentRepository.ObtenerDetallesPago(id);
        if (detalleBD == null)
        {
            return OperationResult<string>.Fail();
        }
        
        PayPalPaymentMapper.AplicarCabecera(detalles, detalleBD);
        //Shipping
        if (detalles.Shipping != null && detalleBD.PayPalPaymentShipping?.Any() != true)
        {
            var envio = PayPalPaymentMapper.ToShipping(detalles.Shipping, detalleBD);
            if (envio != null)
                await _paymentRepository.AgregarInfoEnvioAsync(envio);
        }
        // Capturas: solo las que aún no están en BD
        if (detalles.Captures != null && detalles.Captures.Any())
        {
            var capturasExistentes = detalleBD.PayPalPaymentCaptures
                .Select(c => c.CaptureId)
                .ToHashSet();

            foreach (var capture in detalles.Captures)
            {
                if (capturasExistentes.Contains(capture.CaptureId))
                    continue;

                var paypalCapture = PayPalPaymentMapper.ToCapture(capture, detalleBD.Id, pedidoId);
                await _paymentRepository.AgregarCaptureAsync(paypalCapture);
            }
        }

        // Reembolsos: solo los que aún no están en BD
        if (detalles.Refunds != null && detalles.Refunds.Any())
        {
            var reembolsosExistentes = detalleBD.PayPalPaymentRefunds
                .Select(r => r.RefundId)
                .ToHashSet();

            foreach (var refund in detalles.Refunds)
            {
                if (reembolsosExistentes.Contains(refund.RefundId))
                    continue;

                var paypalRefund = PayPalPaymentMapper.ToRefund(refund, detalleBD.Id, pedidoId);
                await _paymentRepository.AgregarRefundAsync(paypalRefund);
            }
        }

        // Items: solo los que aún no están en BD
        if (detalles.Items != null && detalles.Items.Any())
        {
            var itemsExistentes = detalleBD.PayPalPaymentItems
                .Select(i => $"{i.ItemName}|{i.ItemSku}")
                .ToHashSet();

            foreach (var item in detalles.Items)
            {
                if (itemsExistentes.Contains($"{item.Name}|{item.Sku}"))
                    continue;

                var paymentItem = PayPalPaymentMapper.ToItem(item, detalleBD.Id);
                await _paymentRepository.AgregarPagoItemAsync(paymentItem);
            }
        }

   
        await _paymentRepository.ActualizarDetallePagoAsync(detalleBD);

        return OperationResult<string>.Ok("Sincronizacion exitosa");
    }
   

    public async Task<OperationResult<int>> RegistrarCapturaYMarcarPedidoPagadoAsync(
        PaymentCapturedDto capture,
        string paymentId)
    {
        if (string.IsNullOrWhiteSpace(capture.CaptureId) ||
            string.IsNullOrWhiteSpace(capture.Currency) ||
            string.IsNullOrWhiteSpace(paymentId))
        {
            _logger.LogWarning("Parámetros inválidos al confirmar pago: captureId, currency u paymentId vacíos");
            return OperationResult<int>.Fail();
        }

        int userId = _currentUserAccessor.GetCurrentUserId();

        var pedido = await _orderRepository.ObtenerPedidoPendienteUsuarioAsync(userId);
        if (pedido == null)
        {
            _logger.LogWarning("No se encontró order pendiente para el usuario {UsuarioId}", userId);
            return OperationResult<int>.Fail();
        }


        var paymentDetail = await _paymentRepository.ObtenerDetallesPago(paymentId);

        if (paymentDetail == null)
        {
            paymentDetail = PayPalPaymentFactory.CrearDetallePagoPendiente(capture, paymentId, pedido);
            await _paymentRepository.AgregarDetallePagoAsync(paymentDetail);
        }

        var capturePayment = PayPalPaymentFactory.CrearCapturaConfirmacion(capture, paymentId, pedido.Id);
        await _paymentRepository.AgregarCaptureAsync(capturePayment);

        PedidosFactory.AplicarPagoConfirmado(pedido, capture);

        await _orderRepository.ActualizarPedidoAsync(pedido);

        return OperationResult<int>.Ok(pedido.Id,
            "Captura registrada y pedido marcado como pagado; pendiente de sincronización con PayPal.");
    }

    public async Task<OperationResult<string>> AddInfoTrackingOrder(int pedidoId, string tracking, string carrier)
    {
        var pedido = await _orderRepository.ObtenerPedidoPorIdAsync(pedidoId);
        if (pedido == null)
            return OperationResult<string>.Fail();

        PedidosFactory.AplicarInfoTracking(pedido, tracking, carrier);
        await _orderRepository.ActualizarPedidoAsync(pedido);
        return OperationResult<string>.Ok("Informacion agregada");
    }

    public async Task<OperationResult<DetalleOrdenDto>> GetOrderDetailsAsync(int id)
    {
        var pedido = await _orderRepository.ObtenerPedidoConProductoAsync(id);
        if (pedido == null)
        {
            return OperationResult<DetalleOrdenDto>.Fail();
        }
        
        var detalles = pedido.DetallePedido?.ToList() ;
        if (pedido.EsCarrito && !detalles.Any())
        {
            return OperationResult<DetalleOrdenDto>.Fail("El carrito está vacío.");
        }

     
        var capturas = await _orderRepository.ObtenerCapturasPorPedidoAsync(id);
        var paymentId = capturas.FirstOrDefault()?.PaymentId;
        var pedidoUsuario = await _userRepository.ObtenerUsuarioPorId(pedido.IdUsuario);

        var dto = DetalleOrdenMapper.ToDto(pedido, detalles, paymentId, pedidoUsuario);

        return OperationResult<DetalleOrdenDto>.Ok(dto);
    }
}