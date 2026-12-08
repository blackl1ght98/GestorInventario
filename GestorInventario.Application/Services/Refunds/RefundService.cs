
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Rembolso;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal.Refunds;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Mappers;
using GestorInventario.Application.Services.Common;
using GestorInventario.Domain.Common;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;


namespace GestorInventario.Application.Services.Refunds
{
    public class RefundService : IRefundService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly ICurrentUserAccessor _currentUserAccesor;
        private readonly IPaypalRepository _paypalRepository;
        private readonly IPaypalOrderService _paypalOrderService;
        private readonly IPaypalRefundService _paypalRefundService;
        private readonly ILogger<RefundService> _logger;
        private readonly IPaymentService _paymentService;
        private readonly IUserRepository _userRepository;
        private readonly IProductRepository _productRepository;

        public RefundService(IOrderRepository orderRepository, ICurrentUserAccessor currentUserAccesor,
            IPaypalRepository paypalRepository, IPaymentService paymentService, IUserRepository userRepository,
            IProductRepository productRepository, IPaypalOrderService paypalOrderService,
            IPaypalRefundService paypalRefundService, ILogger<RefundService> logger)
        {
            _orderRepository = orderRepository;
            _currentUserAccesor = currentUserAccesor;
            _paypalRepository = paypalRepository;
            _paypalOrderService = paypalOrderService;
            _paypalRefundService = paypalRefundService;
            _logger = logger;
            _paymentService = paymentService;
            _userRepository = userRepository;
            _productRepository = productRepository;

        }
        // ============================================
        // REEMBOLSO PARCIAL
        // ============================================
        public async Task<OperationResult<(int pedidoId, int detalleId, decimal precioProducto, string motivo)>>
            RealizarRembolsoParcial(RefundPartialDto request)
        {
            var detallePedido = await _orderRepository.ObtenerDetalleParaReembolsoAsync(request.DetalleId);
            if (detallePedido == null)
                return OperationResult<(int, int, decimal, string)>.Fail("No se encontró el detalle del pedido.");
            var pedido = await _orderRepository.ObtenerPedidoPorIdAsync(detallePedido.PedidoId);
            if (pedido == null)
            {
                return OperationResult<(int, int, decimal, string)>.Fail("No se encontró el pedido.");
            }

            var pedidoCompleto = detallePedido.Pedido;
            if (pedidoCompleto == null)
                return OperationResult<(int, int, decimal, string)>.Fail("No se encontró el pedido asociado.");

            var captureInfo = pedidoCompleto.PayPalPaymentCaptures?.FirstOrDefault();
            if (captureInfo == null || string.IsNullOrEmpty(captureInfo.PaymentId) ||
                string.IsNullOrEmpty(captureInfo.CaptureId))
                return OperationResult<(int, int, decimal, string)>.Fail(
                    "El pedido no tiene captura de PayPal asociada.");

            // 2. CALCULAR MONTO
            var precioSinIva = detallePedido.Producto.Precio;
            var montoSolicitadoConIva = CalculadoraFiscal.CalcularPrecioConIva(precioSinIva);

            // 3. VERIFICAR ESTADO EN PAYPAL
            var resultRefund = await _paypalOrderService
                .ObtenerDetallesPagoEjecutadoAsync(captureInfo.PaymentId)
                .Bind(details =>
                    PaypalRefundCalculator.CalcularMontoDisponibleYEstado(
                        details, montoSolicitadoConIva, request.Currency));

            if (resultRefund.IsFailure)
                return OperationResult<(int, int, decimal, string)>.Fail(resultRefund.Message);

            var finalRefund = resultRefund.Data;
            var usuarioActual = _currentUserAccesor.GetCurrentUserId();

            // 4/5. Reembolso en PayPal y confirmación en BD encadenados: si el
            // reembolso falla, BindAsync propaga el mensaje y no toca la BD.
            return await ReembolsarEnPayPalAsync(
                    captureId: captureInfo.CaptureId,
                    paymentId: captureInfo.PaymentId,
                    montoReembolso: finalRefund.MontoReembolso,
                    montoSolicitado: montoSolicitadoConIva,
                    currency: pedidoCompleto.Currency,
                    nota: $"Reembolso parcial order #{pedidoCompleto.Id} - {request.Motivo}")
                .BindAsync(async reembolso =>
                {
                    var pedidoUsuario = await _userRepository.ObtenerUsuarioPorId(pedido.IdUsuario);

                    var dto = new NewRefundDto
                    {
                        NumeroPedido = pedidoCompleto.NumeroPedido,
                        NombreCliente = pedidoUsuario.NombreCompleto,
                        EmailCliente = pedidoUsuario.Email,
                        FechaRembolso = DateTime.UtcNow,
                        MotivoRembolso = request.Motivo,
                        EstadoRembolso = EstadoRembolso.Aprobado.ToString(),
                        ReembolsoCompletado = true,
                        UsuarioId = usuarioActual,
                        PedidoId = pedidoCompleto.Id,
                        RefundIdPayPal = reembolso.RefundId,
                        MontoRembolsado = finalRefund.MontoReembolso,
                        Currency = pedidoCompleto.Currency,
                        TipoRembolso = TipoRembolso.Parcial.ToString(),
                    };

                    // A. Crear el registro del reembolso directamente con estado Aprobado y su RefundId definitivo
                    var nuevoRembolso = RembolsoMapper.CrearRembolso(dto);
                    await _paypalRepository.AgregarRembolsoAsync(nuevoRembolso);

                    // B. Marcar el detalle específico como reembolsado
                    detallePedido.Rembolsado = true;
                    await _orderRepository.ActualizarDetallePedidoAsync(detallePedido);

                    // C. Evaluar si todos los detalles están reembolsados para actualizar el estado global del pedido.
                   
                    var detallesDelPedido = await _orderRepository.ObtenerDetallesPorPedidoAsync(pedidoCompleto.Id);
                    bool todosReembolsados = detallesDelPedido.All(d => d.Rembolsado);
                    pedidoCompleto.EstadoPedido = todosReembolsados
                        ? EstadoPedido.Rembolsado.ToString()
                        : EstadoPedido.RembolsoParcial.ToString();

                    await _orderRepository.ActualizarPedidoAsync(pedidoCompleto);

                    return OperationResult<(int, int, decimal, string)>.Ok(
                        (pedidoCompleto.Id, detallePedido.Id, detallePedido.Producto.Precio, request.Motivo),
                        "Reembolso parcial realizado con éxito"
                    );
                });
        }

        /// <summary>
        /// Ejecuta el reembolso en PayPal y gestiona los falsos positivos
        /// (PayPal responde que el monto excede pero el reembolso ya existe).
        /// </summary>
        private Task<OperationResult<(string RefundId, decimal AmountRefunded)>> ReembolsarEnPayPalAsync(
            string captureId,
            string paymentId,
            decimal montoReembolso,
            decimal montoSolicitado,
            string currency,
            string nota) =>
            _paypalRefundService.RefundCaptureAsync(
                    captureId: captureId,
                    amount: montoReembolso,
                    currency: currency,
                    nota: nota)
                .BindResultAsync(async resultado =>
                {
                    if (resultado.Success)
                        return resultado;

                    if (!resultado.Message.Contains("REFUND_AMOUNT_EXCEEDED") &&
                        !resultado.Message.Contains("UnprocessableEntity"))
                        return OperationResult<(string RefundId, decimal AmountRefunded)>.Fail(resultado.Message);

                    var updatedCaptureResult =
                        await _paypalOrderService.ObtenerDetallesPagoEjecutadoAsync(paymentId);
                    if (updatedCaptureResult.IsFailure)
                        return OperationResult<(string RefundId, decimal AmountRefunded)>.Fail(
                            $"Error al verificar estado en PayPal: {updatedCaptureResult.Message}");

                    var orderDetails = updatedCaptureResult.Unwrap();
                    if (!await _paypalRefundService.VerificarReembolsoExistenteAsync(orderDetails, montoSolicitado))
                        return OperationResult<(string RefundId, decimal AmountRefunded)>.Fail(
                            "El monto excede el disponible.");

                    var refundIdExistente =
                        _paypalRefundService.ObtenerRefundIdPorMonto(orderDetails, montoSolicitado);
                    return OperationResult<(string RefundId, decimal AmountRefunded)>.Ok(
                        (refundIdExistente ?? "UNKNOWN", montoReembolso), "Reembolso ya existente");
                });

        public async Task<OperationResult<RembolsoTotal>> EjecutarReembolsoTotalAsync(RefundFullDto request)
        {
            var pedido = await _orderRepository
                .ObtenerPedidoPorIdAsync(request.PedidoId);

            if (pedido == null)
                return OperationResult<RembolsoTotal>.Fail();

            pedido.DetallePedido = await _orderRepository.ObtenerDetallesPorPedidoAsync(request.PedidoId);

            var reembolsoPrevio = pedido.Rembolso?
                .FirstOrDefault(r => r.ReembolsoCompletado == true);

            if (reembolsoPrevio != null)
            {
                return OperationResult<RembolsoTotal>.Ok();
            }

            var capturas = await _orderRepository.ObtenerCapturasPorPedidoAsync(request.PedidoId);
            var captura = capturas.FirstOrDefault();
            var captureId = captura?.CaptureId;
            if (string.IsNullOrEmpty(captureId))
                return OperationResult<RembolsoTotal>.Fail();

            // ============================================
            // 2. CALCULAR MONTO A REEMBOLSAR (todas las líneas
            //    aún no reembolsadas, según BD, con su cantidad real)
            // ============================================

            var detallesPendientes = pedido.DetallePedido
                .Where(d => !(d.Rembolsado))
                .ToList();

            if (!detallesPendientes.Any())
                return OperationResult<RembolsoTotal>.Fail();

            var productos = await _productRepository.ObtenerProductosPorIdsAsync(
                detallesPendientes.Select(d => d.ProductoId).Distinct());
            var productosPorId = productos.ToDictionary(p => p.Id);

            var (_, _, montoSolicitadoConIva) = CalculadoraFiscal.CalcularTotales(
                detallesPendientes.Select(d => (productosPorId[d.ProductoId].Precio, d.Cantidad))
            );


            // ============================================
            // 3. VERIFICAR CONTRA PAYPAL (fuente de verdad real)
            // ============================================

            var calculo = await _paypalOrderService.ObtenerDetallesPagoEjecutadoAsync(captura!.PaymentId)
                .Bind(details => PaypalRefundCalculator.CalcularMontoDisponibleYEstado(
                    details, montoSolicitadoConIva, request.Currency));

            if (calculo.IsFailure)
                return OperationResult<RembolsoTotal>.Fail(calculo.Message);

            var finalRefund = calculo.Unwrap();

            var refundResult = await _paypalRefundService.RefundCaptureAsync(
                captureId: captureId,
                amount: finalRefund.MontoReembolso,
                currency: request.Currency,
                nota: $"Reembolso del pedido con numero #{pedido.NumeroPedido}");

            if (!refundResult.Success)
                return OperationResult<RembolsoTotal>.Fail();

            var procesar = await ProcesarRembolsoTotalAsync(
                pedido.Id,
                refundResult.Data.RefundId,
                refundResult.Data.AmountRefunded);
            if (!procesar.Success)
            {
                return OperationResult<RembolsoTotal>.Fail();
            }

            var amountRefunded = refundResult.Data.AmountRefunded;
            var pedidoId = pedido.Id;
            var dto = new RembolsoTotal
            {
                PedidoId = pedidoId,
                AmountRefunded = amountRefunded,
                DetallesIds = detallesPendientes.Select(d => d.Id).ToList()
            };
            return OperationResult<RembolsoTotal>.Ok(dto);
        }

        // ============================================
        // REEMBOLSO TOTAL
        // ============================================
        // Marca TODAS las líneas del order como reembolsadas y registra el importe
        // que PayPal devolvió realmente en esta operación (no el total del order).
        private async Task<OperationResult<string>> ProcesarRembolsoTotalAsync(
            int pedidoId, string refundId, decimal montoReembolsado)
        {
            var pedido = await _orderRepository.ObtenerPedidoPorIdAsync(pedidoId);

            if (pedido == null)
                return OperationResult<string>.Fail();

            pedido.DetallePedido = await _orderRepository.ObtenerDetallesPorPedidoAsync(pedidoId);

            pedido.EstadoPedido = EstadoPedido.Rembolsado.ToString();

            if (pedido.DetallePedido != null)
            {
                foreach (var detalle in pedido.DetallePedido)
                {
                    detalle.Rembolsado = true;
                }
            }

            await _orderRepository.ActualizarPedidoAsync(pedido);

            var usuarioActual = _currentUserAccesor.GetCurrentUserId();
            var rembolsoExistente = await _paypalRepository.ObtenRembolsoAsync(pedido.NumeroPedido);
            var pedidoUsuario = await _userRepository.ObtenerUsuarioPorId(pedido.IdUsuario);

            // Un registro ya completado (por ejemplo, un parcial anterior) se conserva
            // como historial: el total se guarda como un registro nuevo.
            if (rembolsoExistente == null || rembolsoExistente.ReembolsoCompletado == true)
            {
                var dto = new NewRefundDto
                {
                    NumeroPedido = pedido.NumeroPedido,
                    NombreCliente = pedidoUsuario.NombreCompleto,
                    EmailCliente = pedidoUsuario.Email,
                    FechaRembolso = DateTime.UtcNow,
                    MotivoRembolso = "Rembolso solicitado por el usuario",
                    EstadoRembolso = EstadoRembolso.Aprobado.ToString(),
                    ReembolsoCompletado = true,
                    UsuarioId = usuarioActual,
                    PedidoId = pedido.Id,
                    RefundIdPayPal = refundId,
                    MontoRembolsado = montoReembolsado,
                    Currency = pedido.Currency,
                    TipoRembolso = TipoRembolso.Total.ToString(),
                };
                var rembolso = RembolsoMapper.CrearRembolso(dto);
                await _paypalRepository.AgregarRembolsoAsync(rembolso);
                return OperationResult<string>.Ok("Rembolso procesado con éxito");
            }

            // Solicitud pendiente (p. ej. EnRevision) que ahora se aprueba.
            rembolsoExistente.EstadoRembolso = EstadoRembolso.Aprobado.ToString();
            rembolsoExistente.ReembolsoCompletado = true;
            rembolsoExistente.TipoRembolso = TipoRembolso.Total.ToString();
            rembolsoExistente.FechaRembolso = DateTime.UtcNow;
            rembolsoExistente.RefundIdPayPal = refundId;
            rembolsoExistente.MontoRembolsado = montoReembolsado;

            await _paypalRepository.ActualizarRembolsoAsync(rembolsoExistente);
            return OperationResult<string>.Ok("Rembolso actualizado con éxito");
        }

        public async Task<OperationResult<string>> RefundFormAsync(RefundDto form)
        {
            var obtenerNumeroPedido = await _orderRepository.ObtenerNumeroPedido(form.NumeroPedido);

            if (obtenerNumeroPedido == null)
            {
                _logger.LogWarning("Solicitud de reembolso rechazada: número {NumeroPedido} inexistente",
                    form.NumeroPedido);
                return OperationResult<string>.Fail();
            }

            int usuarioActual = _currentUserAccesor.GetCurrentUserId();

            var emailCliente = _currentUserAccesor.GetCurrentUserEmail();

            if (string.IsNullOrEmpty(emailCliente))
            {
                _logger.LogWarning("Reembolso sin email del usuario {UserId}", usuarioActual);
            }

            var pedido = await _orderRepository.ObtenerNumeroPedido(form.NumeroPedido);

            if (pedido == null)
            {
                _logger.LogWarning(
                    "Reembolso rechazado: pedido {NumeroPedido} no encontrado", form.NumeroPedido);
                return OperationResult<string>.Fail();
            }

            var capture = pedido.PayPalPaymentCaptures?.FirstOrDefault();
            var orderId = capture?.PaymentId;

            if (string.IsNullOrEmpty(orderId))
            {
                _logger.LogWarning(
                    "El pedido con numero {NumeroPedido} no tiene PaymentId de PayPal", form.NumeroPedido);
                return OperationResult<string>.Fail();
            }

            var detallespago = await _paypalOrderService.ObtenerDetallesPagoEjecutadoAsync(orderId);

            if (!detallespago.Success)
            {
                _logger.LogError(
                    "Error al obtener detalles de PayPal para orderId {OrderId}: {Message}",
                    orderId, detallespago.Message);
                return OperationResult<string>.Fail();
            }

            var detalles = detallespago.Unwrap();


            var resultado = await _paymentService.ProcesarRembolso(
                detalles,
                usuarioActual,
                form,
                obtenerNumeroPedido.Id,
                emailCliente);

            if (!resultado.Success)
            {
                _logger.LogError(
                    "Error al procesar reembolso del pedido {NumeroPedido}: {Message}",
                    form.NumeroPedido, resultado.Message);
                return OperationResult<string>.Fail();
            }

            return OperationResult<string>.Ok();
        }
    }
}