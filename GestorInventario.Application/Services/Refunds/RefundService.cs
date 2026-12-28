using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.Interfaces.EmailServices;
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
    /// <summary>
    /// Orquesta los tres flujos de reembolso de la aplicación:
    /// - Parcial: reembolsa una línea, registra el reembolso aprobado y recalcula el estado del pedido.
    /// - Total: reembolsa las líneas pendientes y cierra el pedido con el importe real devuelto por PayPal.
    /// - Formulario: valida la solicitud del usuario y delega el procesamiento en IPaymentService.
    /// Regla común: PayPal se consulta antes de escribir en BD; si falla, no se persiste ningún cambio.
    /// </summary>
    public class RefundService : IRefundService
    {
        private readonly IPedidoRepository _pedidoRepository;
        private readonly ICurrentUserAccessor _currentUserAccesor;
        private readonly IPaypalRepository _paypalRepository;
        private readonly IPaypalOrderService _paypalOrderService;
        private readonly IPaypalRefundService _paypalRefundService;
        private readonly ILogger<RefundService> _logger;
        private readonly IPaymentService _paymentService;
        private readonly IUserRepository _userRepository;
        private readonly IProductRepository _productRepository;
        private readonly IEmailService _emailService;

        public RefundService(IPedidoRepository pedidoRepository, ICurrentUserAccessor currentUserAccesor,
            IPaypalRepository paypalRepository, IPaymentService paymentService, IUserRepository userRepository,
            IProductRepository productRepository, IPaypalOrderService paypalOrderService,
            IPaypalRefundService paypalRefundService, IEmailService emailService, ILogger<RefundService> logger)
        {
            _pedidoRepository = pedidoRepository;
            _currentUserAccesor = currentUserAccesor;
            _paypalRepository = paypalRepository;
            _paypalOrderService = paypalOrderService;
            _paypalRefundService = paypalRefundService;
            _logger = logger;
            _paymentService = paymentService;
            _userRepository = userRepository;
            _productRepository = productRepository;
            _emailService = emailService;
        }

        // ============================================
        // REEMBOLSO PARCIAL
        // ============================================
        public async Task<OperationResult<(int pedidoId, int detalleId, decimal precioProducto, string motivo)>>
            RealizarRembolsoParcial(RefundPartialDto request)
        {
            // 1/5. Cargar la línea a reembolsar y su pedido. Conviven dos vistas del
            // mismo pedido: `pedido` (consulta directa, solo para IdUsuario) y
            // `pedidoCompleto` (navegación de la línea, que trae capturas y número
            // de pedido). No se unifican: la consulta directa no incluye capturas.
            var detallePedido = await _pedidoRepository.ObtenerDetalleParaReembolsoAsync(request.DetalleId);
            if (detallePedido == null)
                return OperationResult<(int, int, decimal, string)>.Fail("No se encontró el detalle del pedido.");
            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(detallePedido.PedidoId);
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

            // 2/5. Importe a solicitar: precio del producto con IVA. Es el techo
            // que se envía a PayPal, que puede devolver un importe distinto.
            var precioSinIva = detallePedido.Producto.Precio;
            var montoSolicitadoConIva = CalculadoraFiscal.CalcularPrecioConIva(precioSinIva);

            // 3/5. PayPal es la fuente de verdad: calcula cuánto queda disponible
            // y ajusta el importe. Si falla, no se escribe en la BD.
            var resultRefund = await _paypalOrderService
                .ObtenerDetallesPagoEjecutadoAsync(captureInfo.PaymentId)
                .Bind(details =>
                    PaypalRefundCalculator.CalcularMontoDisponibleYEstado(
                        details, montoSolicitadoConIva, request.Currency));

            if (resultRefund.IsFailure)
                return OperationResult<(int, int, decimal, string)>.Fail(resultRefund.Message);

            var finalRefund = resultRefund.Data!;
            var usuarioActual = _currentUserAccesor.GetCurrentUserId();

            // 4/5. Reembolso en PayPal y confirmación en BD encadenados: si el
            // reembolso falla, BindAsync propaga el mensaje y no toca la BD.
            return await RembolsarEnPayPalAsync(
                    captureId: captureInfo.CaptureId,
                    paymentId: captureInfo.PaymentId,
                    montoReembolso: finalRefund.MontoReembolso,
                    montoSolicitado: montoSolicitadoConIva,
                    currency: pedidoCompleto.Currency,
                    nota: $"Reembolso parcial pedido #{pedidoCompleto.Id} - {request.Motivo}")
                .BindAsync(async reembolso =>
                {
                    var pedidoUsuario = await _userRepository.ObtenerUsuarioPorIdAsync(pedido.IdUsuario);
                    if (pedidoUsuario is null)
                        return OperationResult<(int, int, decimal, string)>.Fail(
                            "No se encontró el usuario del pedido.");

                    var dto = new NuevoRembolsoDto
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
                        // Importe real confirmado por PayPal, no el calculado.
                        MontoRembolsado = reembolso.AmountRefunded,
                        Currency = pedidoCompleto.Currency,
                        TipoRembolso = TipoRembolso.Parcial.ToString(),
                    };

                    // A. Crear el registro del reembolso directamente con estado Aprobado y su RefundId definitivo
                    var nuevoRembolso = RembolsoMapper.CrearRembolso(dto);
                    await _paypalRepository.AgregarRembolsoAsync(nuevoRembolso);

                    // B. Marcar el detalle específico como reembolsado
                    detallePedido.Rembolsado = true;
                    await _pedidoRepository.ActualizarDetallePedidoAsync(detallePedido);

                    // C. Evaluar si todos los detalles están reembolsados para actualizar el estado global del pedido.

                    var detallesDelPedido = await _pedidoRepository.ObtenerDetallesPorPedidoAsync(pedidoCompleto.Id);
                    bool todosReembolsados = detallesDelPedido.All(d => d.Rembolsado);
                    pedidoCompleto.EstadoPedido = todosReembolsados
                        ? EstadoPedido.Rembolsado.ToString()
                        : EstadoPedido.RembolsoParcial.ToString();

                    await _pedidoRepository.ActualizarPedidoAsync(pedidoCompleto);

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
        private Task<OperationResult<(string RefundId, decimal AmountRefunded)>> RembolsarEnPayPalAsync(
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

        public async Task<OperationResult<RembolsoTotal>> EjecutarReembolsoTotalAsync(RefundTotalRequestDto request)
        {
            // 1/7. Cargar pedido y líneas pendientes (no reembolsadas).
            var pedido = await _pedidoRepository
                .ObtenerPedidoPorIdAsync(request.PedidoId);

            if (pedido == null)
                return OperationResult<RembolsoTotal>.Fail();

            pedido.DetallePedido = await _pedidoRepository.ObtenerDetallesPorPedidoAsync(request.PedidoId);

            // 2/7. Idempotencia: solo se corta si NO queda ninguna línea por reembolsar
            // (Ok vacío: el controlador no debe notificar de nuevo). Un reembolso parcial
            // previo no bloquea el total, porque aún puede haber líneas pendientes.
            if (!pedido.DetallePedido.Any(d => !d.Rembolsado))
            {
                return OperationResult<RembolsoTotal>.Ok();
            }

            // 3/7. Obtener la captura de PayPal del pedido.
            var capturas = await _pedidoRepository.ObtenerCapturasPorPedidoAsync(request.PedidoId);
            var captura = capturas.FirstOrDefault();
            var captureId = captura?.CaptureId;
            if (string.IsNullOrEmpty(captureId))
                return OperationResult<RembolsoTotal>.Fail();

            // 4/7. Calcular monto teórico: suma de (precio + IVA) * cantidad
            // de cada línea que aún no está marcada como reembolsada.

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

            // 5/7. PayPal es la fuente de verdad: consulta los detalles de la captura
            // y calcula cuánto queda realmente disponible (puede ser menor al teórico
            // si ya hubo reembolsos parciales no reflejados en nuestra BD).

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

            // 6/7. Ejecutar RefundCaptureAsync con el monto real calculado por PayPal.
            // 7/7. Persistir: el helper recarga el pedido, marca todas las líneas
            // pendientes como reembolsadas, pone el estado del pedido a "Rembolsado"
            // y crea/actualiza el registro en LogRembolso con el importe que PayPal
            // realmente devolvió (no el teórico).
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
        // REEMBOLSO TOTAL (helper privado)
        // ============================================
        // Se llama tras RefundCaptureAsync exitoso. Recarga el pedido para
        // tener estado fresco, marca TODAS las líneas como reembolsadas,
        // pone el estado a "Rembolsado" y registra/actualiza LogRembolso
        // con el importe real que PayPal devolvió. Dos ramas:
        // - Sin registro previo o ya completado: crea uno nuevo (historial).
        // - Pendiente (ej. EnRevision): lo aprueba con datos finales de PayPal.
        private async Task<OperationResult<string>> ProcesarRembolsoTotalAsync(
            int pedidoId, string refundId, decimal montoReembolsado)
        {
            // 1/4. Recargar pedido y líneas para tener estado fresco tras PayPal.
            var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);

            if (pedido == null)
                return OperationResult<string>.Fail();

            pedido.DetallePedido = await _pedidoRepository.ObtenerDetallesPorPedidoAsync(pedidoId);

            // 2/4. Marcar TODAS las líneas como reembolsadas y estado a "Rembolsado".
            pedido.EstadoPedido = EstadoPedido.Rembolsado.ToString();

            if (pedido.DetallePedido != null)
            {
                foreach (var detalle in pedido.DetallePedido)
                {
                    detalle.Rembolsado = true;
                }
            }

            await _pedidoRepository.ActualizarPedidoAsync(pedido);

            // 3/4. Obtener usuario, registro previo y datos del cliente.
            var usuarioActual = _currentUserAccesor.GetCurrentUserId();
            var rembolsoExistente = await _paypalRepository.ObtenerRembolsoPorNumeroPedidoAsync(pedido.NumeroPedido);
            var pedidoUsuario = await _userRepository.ObtenerUsuarioPorIdAsync(pedido.IdUsuario);
            if (pedidoUsuario is null)
                return OperationResult<string>.Fail("No se encontró el usuario del pedido.");

            // 4/4. Idempotencia: sin registro o ya completado => crear historial;
            // pendiente (ej. EnRevision) => aprobar con datos finales de PayPal.
            if (rembolsoExistente == null || rembolsoExistente.ReembolsoCompletado == true)
            {
                var dto = new NuevoRembolsoDto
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

        public async Task<OperationResult<string>> RefundFormAsync(RefundFormDto form)
        {
            // 1/4. Validar pedido por número (trae capturas incluidas).
            var pedido = await _pedidoRepository.ObtenerNumeroPedidoAsync(form.NumeroPedido);

            if (pedido == null)
            {
                _logger.LogWarning("Solicitud de reembolso rechazada: número {NumeroPedido} inexistente",
                    form.NumeroPedido);
                return OperationResult<string>.Fail();
            }

            int usuarioActual = _currentUserAccesor.GetCurrentUserId();

            if (pedido.IdUsuario != usuarioActual && !_currentUserAccesor.IsAdmin())
            {
                _logger.LogWarning("Solicitud de reembolso rechazada: el pedido {NumeroPedido} no pertenece al usuario {UserId}", form.NumeroPedido, usuarioActual);
                return OperationResult<string>.Fail("No puedes solicitar el reembolso de un pedido que no es tuyo.");
            }

            // 2/4. Obtener email del usuario actual.
            var emailCliente = _currentUserAccesor.GetCurrentUserEmail();

            if (string.IsNullOrEmpty(emailCliente))
            {
                _logger.LogWarning("Reembolso sin email del usuario {UserId}", usuarioActual);
            }

            // 3/4. Extraer PaymentId de la primera captura de PayPal.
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

            // 4/4. Delegar en PaymentService: orquesta reembolso en PayPal y persistencia.
            var detalles = detallespago.Unwrap();

            var resultado = await _paymentService.ProcesarRembolsoAsync(
                detalles,
                usuarioActual,
                form,
                pedido.Id,
                emailCliente!);

            if (!resultado.Success)
            {
                _logger.LogError(
                    "Error al procesar reembolso del pedido {NumeroPedido}: {Message}",
                    form.NumeroPedido, resultado.Message);
                return OperationResult<string>.Fail();
            }

            return OperationResult<string>.Ok();
        }

        public async Task<OperationResult<string>> EnviarEmailNotificacionRembolsoAsync(
            int pedidoId, IEnumerable<int> detalleIdsReembolsados, decimal montoReembolsado, string motivo)
        {
            try
            {
                var pedido = await _pedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);

                if (pedido == null)
                {
                    _logger.LogWarning("No se encontró el pedido con ID {PedidoId}", pedidoId);
                    return OperationResult<string>.Fail("Pedido no encontrado");
                }

                pedido.DetallePedido = await _pedidoRepository.ObtenerDetallesPorPedidoAsync(pedidoId);
                var pedidoUsuario = await _userRepository.ObtenerUsuarioPorIdAsync(pedido.IdUsuario);
                if (pedidoUsuario is null)
                {
                    _logger.LogWarning("No se encontró el usuario {UsuarioId} del pedido {PedidoId}",
                        pedido.IdUsuario, pedidoId);
                    return OperationResult<string>.Fail("Usuario del pedido no encontrado");
                }

                var usuarioPedido = pedidoUsuario.Email ?? "Email no disponible";
                var nombreCliente = pedidoUsuario.NombreCompleto ?? "Cliente";


                var detallesReembolsados = pedido.DetallePedido
                    .Where(d => detalleIdsReembolsados.Contains(d.Id))
                    .ToList();

                var productosPorId = (await _productRepository.ObtenerProductosPorIdsAsync(
                        detallesReembolsados.Select(d => d.ProductoId).Distinct()))
                    .ToDictionary(p => p.Id);

                var productos = detallesReembolsados.Select(d =>
                {
                    var producto = productosPorId.GetValueOrDefault(d.ProductoId);
                    var precioUnitario = producto?.Precio ?? 0;
                    var (subtotalSinIva, iva, totalConIva) =
                        CalculadoraFiscal.CalcularCosteProducto(precioUnitario, d.Cantidad);

                    return new RefundItemsDto
                    {
                        ItemName = producto?.NombreProducto ?? "N/A",
                        ItemQuantity = d.Cantidad,
                        ItemPrice = precioUnitario,
                        ItemCurrency = pedido.Currency,
                        ItemSku = producto?.Descripcion ?? "N/A",
                        PrecioUnitario = precioUnitario,
                        SubtotalSinIva = subtotalSinIva,
                        Iva = iva,
                        TotalConIva = totalConIva,
                    };
                }).ToList();

                var correo = new EmailReembolsoAprobadoDto
                {
                    NumeroPedido = pedido.NumeroPedido,
                    NombreCliente = nombreCliente,
                    EmailCliente = usuarioPedido,
                    FechaRembolso = DateTime.UtcNow,
                    CantidadADevolver = montoReembolsado,
                    MotivoRembolso = motivo,
                    Productos = productos,
                    EsReembolsoTotal = detallesReembolsados.Count == pedido.DetallePedido.Count
                };

                var envio = await _emailService.EnviarNotificacionRembolsoAsync(correo);
                if (!envio.Success)
                {
                    return OperationResult<string>.Fail(envio.Message);
                }

                return OperationResult<string>.Ok("Correo de notificación de reembolso enviado correctamente");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar notificación de reembolso para el pedido ID {PedidoId}",
                    pedidoId);
                return OperationResult<string>.Fail("Error al enviar el correo");
            }
        }
    }
}