using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Application.Factories;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;

using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Pedido;

public class PedidoService : IPedidoService
{
    private readonly ILogger<PedidoService> _logger;
    private readonly IPaymentRepository _paymentRepository;
    private readonly IPaypalOrderService _paypalOrderService;
    private readonly IPedidoRepository _pedidoRepository;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserRepository _userRepository;

    public PedidoService(ILogger<PedidoService> logger, IPedidoRepository pedido,IUserRepository userRepository,
        IPaypalOrderService paypal, IPaymentRepository payment, ICurrentUserAccessor currentUserAccessor)
    {
        _logger = logger;
        _pedidoRepository = pedido;
        _paypalOrderService = paypal;
        _paymentRepository = payment;
        _currentUserAccessor = currentUserAccessor;
        _userRepository = userRepository;
    }

    public async Task<OperationResult<string>> EliminarPedidoAsync(int id)
    {
        var pedido = await _pedidoRepository.ObtenerPedidoParaEliminarAsync(id);
        if (pedido == null)
            return OperationResult<string>.Fail();

        
        if (pedido.EstadoPedido == EstadoPedido.Carrito.ToString()
            && !pedido.PayPalPaymentCaptures.Any())
        {
            await _pedidoRepository.EliminarCarritoDevolviendoStockAsync(pedido);
            return OperationResult<string>.Ok("Carrito eliminado");
        }

        return OperationResult<string>.Fail("No se puede eliminar un pedido con historial");
    }

    public async Task<OperationResult<string>> SincronizarDetallePagoAsync(
        string id, int pedidoId)
    {
        var detallesPayPal = await _paypalOrderService.ObtenerDetallesPagoEjecutadoAsync(id);

        if (!detallesPayPal.Success)
            return OperationResult<string>.Fail(detallesPayPal.Message);

        var detalles = detallesPayPal.Unwrap();

        var detalleBD = await _paymentRepository.ObtenerDetallesPagoAsync(id, incluirReembolsos: true);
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
            {
                var guardado = await _paymentRepository.AgregarInfoEnvioAsync(envio);
                if (!guardado.Success)
                    return OperationResult<string>.Fail(guardado.Message);
            }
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
                var guardado = await _paymentRepository.AgregarCaptureAsync(paypalCapture);
                if (!guardado.Success)
                    return OperationResult<string>.Fail(guardado.Message);
            }
        }

        // Reembolsos: solo los que aún no están en BD
        if (detalles.Refunds != null && detalles.Refunds.Any())
        {
            var rembolsosExistentes = detalleBD.PayPalPaymentRefunds
                .Select(r => r.RefundId)
                .ToHashSet();

            foreach (var refund in detalles.Refunds)
            {
                if (rembolsosExistentes.Contains(refund.RefundId))
                    continue;

                var paypalRefund = PayPalPaymentMapper.ToRefund(refund, detalleBD.Id, pedidoId);
                var guardado = await _paymentRepository.AgregarRefundAsync(paypalRefund);
                if (!guardado.Success)
                    return OperationResult<string>.Fail(guardado.Message);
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
                var guardado = await _paymentRepository.AgregarPagoItemAsync(paymentItem);
                if (!guardado.Success)
                    return OperationResult<string>.Fail(guardado.Message);
            }
        }

   
        var actualizado = await _paymentRepository.ActualizarDetallePagoAsync(detalleBD);
        if (!actualizado.Success)
            return OperationResult<string>.Fail(actualizado.Message);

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

        var pedido = await _pedidoRepository.ObtenerPedidoPendienteUsuarioAsync(userId);
        if (pedido == null)
        {
            _logger.LogWarning("No se encontró pedido pendiente para el usuario {UsuarioId}", userId);
            return OperationResult<int>.Fail();
        }


        var paymentDetail = await _paymentRepository.ObtenerDetallesPagoAsync(paymentId, incluirReembolsos: true);

        if (paymentDetail == null)
        {
            paymentDetail = PayPalPaymentFactory.CrearDetallePagoPendiente(capture, paymentId, pedido);
            var guardadoDetalle = await _paymentRepository.AgregarDetallePagoAsync(paymentDetail);
            if (!guardadoDetalle.Success)
                return OperationResult<int>.Fail(guardadoDetalle.Message);
        }

        var capturePayment = PayPalPaymentFactory.CrearCapturaConfirmacion(capture, paymentId, pedido.Id);
        var guardadoCaptura = await _paymentRepository.AgregarCaptureAsync(capturePayment);
        if (!guardadoCaptura.Success)
            return OperationResult<int>.Fail(guardadoCaptura.Message);

        PedidosFactory.AplicarPagoConfirmado(pedido, capture);

        var guardadoPedido = await _pedidoRepository.ActualizarPedidoAsync(pedido);
        if (!guardadoPedido.Success)
            return OperationResult<int>.Fail(guardadoPedido.Message);

        return OperationResult<int>.Ok(pedido.Id,
            "Captura registrada y pedido marcado como pagado; pendiente de sincronización con PayPal.");
    }

    public async Task<OperationResult<string>> AgregarInfoTrackingAsync(int pedidoId, string tracking, string carrier)
    {
        var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
        if (pedido == null)
            return OperationResult<string>.Fail();

        PedidosFactory.AplicarInfoTracking(pedido, tracking, carrier);
        var guardado = await _pedidoRepository.ActualizarPedidoAsync(pedido);
        if (!guardado.Success)
            return OperationResult<string>.Fail(guardado.Message);

        return OperationResult<string>.Ok("Informacion agregada");
    }

    public async Task<OperationResult<PedidoDetalleDto>> ObtenerDetallesPedidoAsync(int id)
    {
        var pedido = await _pedidoRepository.ObtenerPedidoConProductoAsync(id);
        if (pedido == null)
        {
            return OperationResult<PedidoDetalleDto>.Fail();
        }

        int usuarioActual = _currentUserAccessor.GetCurrentUserId();
        if (pedido.IdUsuario != usuarioActual && !_currentUserAccessor.IsAdmin())
        {
            return OperationResult<PedidoDetalleDto>.Fail("No tienes permiso para ver este pedido.");
        }

        var detalles = pedido.DetallePedido?.ToList() ?? new List<DetallePedido>();
        if (pedido.EsCarrito && !detalles.Any())
        {
            return OperationResult<PedidoDetalleDto>.Fail("El carrito está vacío.");
        }

     
        var capturas = await _pedidoRepository.ObtenerCapturasPorPedidoAsync(id);
        var paymentId = capturas.FirstOrDefault()?.PaymentId;
        var pedidoUsuario = await _userRepository.ObtenerUsuarioPorIdAsync(pedido.IdUsuario);

        var dto = DetalleOrdenMapper.ToDto(pedido, detalles, paymentId, pedidoUsuario);

        return OperationResult<PedidoDetalleDto>.Ok(dto);
    }

    public async Task<OperationResult<string>> CancelarPedidoAsync(int pedidoId)
    {
        var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
        if (pedido == null) return OperationResult<string>.Fail();

        int usuarioActual = _currentUserAccessor.GetCurrentUserId();
        if (pedido.IdUsuario != usuarioActual && !_currentUserAccessor.IsAdmin())
        {
            return OperationResult<string>.Fail("No tienes permiso para cancelar este pedido.");
        }

        // Solo se puede cancelar si no está enviado ni entregado
        if (pedido.EstadoPedido == EstadoPedido.Enviado.ToString()
            || pedido.EstadoPedido == EstadoPedido.Entregado.ToString())
            return OperationResult<string>.Fail("No se puede cancelar un pedido ya enviado");
        if (pedido.EsCarrito)
        {
            return OperationResult<string>.Fail("No se puede cancelar un pedido que esta en el carrito");
           
        }
        pedido.EstadoPedido = EstadoPedido.Cancelado.ToString();
        var actualizar= await _pedidoRepository.ActualizarPedidoAsync(pedido);
        if (!actualizar.Success)
        {
            return OperationResult<string>.Fail(actualizar.Message);
          
        }
        return OperationResult<string>.Ok();
    }

    public async Task<OperationResult<string>> ConfirmarEntregaAsync(int pedidoId)
    {
        var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
        if (pedido == null)   return OperationResult<string>.Fail();

        int usuarioActual = _currentUserAccessor.GetCurrentUserId();
        if (pedido.IdUsuario != usuarioActual && !_currentUserAccessor.IsAdmin())
        {
            return OperationResult<string>.Fail("No tienes permiso para confirmar la entrega de este pedido.");
        }

        if (pedido.EstadoPedido == EstadoPedido.Cancelado.ToString())
            return OperationResult<string>.Fail("No puedes confirmar la entrega de un pedido cancelado" );

        if (pedido.EstadoPedido == EstadoPedido.Carrito.ToString())
            return OperationResult<string>.Fail("No se puede confirmar la entrega de un carrito" );
          

        if (pedido.EstadoPedido != EstadoPedido.Enviado.ToString())
            return OperationResult<string>.Fail("El pedido no está enviado" );
          
        pedido.EstadoPedido = EstadoPedido.Entregado.ToString();
        var actualizar= await _pedidoRepository.ActualizarPedidoAsync(pedido);
        if (!actualizar.Success)
        {
            return OperationResult<string>.Fail(actualizar.Message);
        }
        return OperationResult<string>.Ok();
    }
}