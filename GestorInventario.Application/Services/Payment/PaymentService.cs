using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.DTOS.Checkout;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Application.Factories;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.Common;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;


namespace GestorInventario.Application.Services.Payment
{
    public class PaymentService : IPaymentService
    {
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<PaymentService> _logger;
        private readonly IPaypalOrderService _paypalOrder;
        private readonly IEmailService _emailService;
        private readonly IPaypalRepository _paypalRepository;
        private readonly IUrlService _urlService;

        public PaymentService(ICurrentUserAccessor currentUserAccessor, ILogger<PaymentService> logger,
            IUnitOfWork unit,
            IPaypalOrderService paypalOrder, IEmailService email, IPaypalRepository paypal, IUrlService url)
        {
            _currentUserAccessor = currentUserAccessor;
            _unitOfWork = unit;
            _logger = logger;
            _paypalOrder = paypalOrder;
            _urlService = url;
            _emailService = email;
            _paypalRepository = paypal;
        }

        public async Task<OperationResult<string>> PagarAsync(string moneda, int userId)
        {
            // 1. Info usuario
            var result = await ValidarUsuarioYObtenerInfo(userId);
            if (!result.Success)
                return OperationResult<string>.Fail(result.Message);

            var infoUsuario = result.Data!;

            // 2. Validar carrito
            var resultado = await ValidarCarritoYObtenerItems(userId);
            if (!resultado.Success)
                return OperationResult<string>.Fail(resultado.Message);

            var carrito = resultado.Data!.Carrito;
            var itemsDelCarrito = resultado.Data!.Items;

            // 3. Preparar checkout (calcula subtotal, iva, total)
            moneda = string.IsNullOrEmpty(moneda) ? "EUR" : moneda;
            var preparePayment = itemsDelCarrito
                .Select(i => new PreparePaymentDto
                {
                    ProductoId = i.ProductoId,
                    Cantidad = i.Cantidad
                })
                .ToList();

            var checkout = await PrepararCheckoutParaPagoPayPal(preparePayment, moneda, infoUsuario);

            // 4.  Convertir carrito a pedido PERSISTIENDO los totales calculados
            var shopCart = new PedidoDesdeCarritoDto
            {
                Id = carrito.Id,
                Currency = checkout.Currency,
                Iva = checkout.Iva,
                Subtotal = checkout.Subtotal,
                Total = checkout.TotalAmount,
            };
            var convertido = await ConvertirCarritoAPedido(shopCart);
            if (!convertido.Success)
                return OperationResult<string>.Fail(
                    "El carrito ha expirado o ya fue procesado. Vuelve a añadir los productos.");

            // 5. Procesar pago con PayPal
            var approvalUrl = await ProcesarPagoPayPal(checkout);

            if (!approvalUrl.Success)
                return OperationResult<string>.Fail(approvalUrl.Message);

            // 6. Limpiar
            await EliminarCarritosVaciosUsuario(userId);

            return OperationResult<string>.Ok(approvalUrl.Data, "Redirigiendo a paypal");
        }

        public async Task<OperationResult<string>> ReintentarPagoAsync(int pedidoId)
        {
            var pedido = await _unitOfWork.PedidoRepository.ObtenerPedidoPorIdAsync(pedidoId);
            if (pedido == null)
                return OperationResult<string>.Fail();

            if (pedido.EstadoPedido == EstadoPedido.Cancelado.ToString())
                return OperationResult<string>.Fail("No puedes pagar un pedido ya cancelado");

            if (pedido.EstadoPedido != EstadoPedido.Pendiente.ToString())
                return OperationResult<string>.Fail("El pedido no está pendiente de pago.");

            var itemsPedido = await _unitOfWork.PedidoRepository.ObtenerDetallesConProductoAsync(pedidoId);
            if (!itemsPedido.Any())
                return OperationResult<string>.Fail("El pedido no tiene productos.");

            var userId = _currentUserAccessor.GetCurrentUserId();
            var result = await ValidarUsuarioYObtenerInfo(userId);
            if (!result.Success)
                return OperationResult<string>.Fail(result.Message);


            var preparePayment = itemsPedido
                .Select(i => new PreparePaymentDto
                {
                    ProductoId = i.ProductoId,
                    Cantidad = i.Cantidad
                })
                .ToList();

            var checkout = await PrepararCheckoutParaPagoPayPal(
                preparePayment,
                pedido.Currency ?? "EUR",
                result.Data!);


            checkout.Subtotal = pedido.Subtotal;
            checkout.Iva = pedido.Iva;
            checkout.TotalAmount = pedido.Total;


            var approvalUrl = await ProcesarPagoPayPal(checkout);
            if (!approvalUrl.Success)
                return OperationResult<string>.Fail(approvalUrl.Message);


            return OperationResult<string>.Ok(approvalUrl.Data, "Redirigiendo a paypal");
        }

        private async Task<OperationResult<DatosContactoCheckoutDto>> ValidarUsuarioYObtenerInfo(int usuarioId)
        {
            var usuarioActual = await _unitOfWork.UserRepository.ObtenerUsuarioPorIdAsync(usuarioId);
            if (usuarioActual == null)
            {
                return OperationResult<DatosContactoCheckoutDto>.Fail();
            }

            // La dirección puede venir vacía en BD: dividir una sola vez y sin null.
            var partesDireccion = (usuarioActual.Direccion ?? string.Empty).Split(',');
            var infoUsuario = new DatosContactoCheckoutDto
            {
                NombreCompleto = usuarioActual.NombreCompleto ?? "Nombre no facilitado",
                Telefono = usuarioActual.Telefono ?? "Telefono no facilitado",
                CodigoPostal = usuarioActual.CodigoPostal,
                Ciudad = usuarioActual.Ciudad ?? "Ciudad no facilitado",
                Line1 = partesDireccion[0].Trim(),
                Line2 = partesDireccion.Length > 1 ? partesDireccion[1].Trim() : string.Empty
            };

            return OperationResult<DatosContactoCheckoutDto>.Ok(infoUsuario);
        }

        private async Task<OperationResult<CarritoConItemsDto>> ValidarCarritoYObtenerItems(int userId)
        {
            var carrito = await _unitOfWork.CarritoRepository.ObtenerCarritoUsuarioAsync(userId);

            if (carrito == null)
            {
                return OperationResult<CarritoConItemsDto>.Fail("No se encontró un carrito para el usuario.");
            }

            var itemsDelCarrito = await _unitOfWork.CarritoRepository.ObtenerItemsDelCarritoAsync(carrito.Id);
            if (!itemsDelCarrito.Any())
            {
                return OperationResult<CarritoConItemsDto>.Fail("El carrito está vacío.");
            }

            var resultado = new CarritoConItemsDto
            {
                Carrito = carrito,
                Items = itemsDelCarrito
            };

            return OperationResult<CarritoConItemsDto>.Ok(resultado);
        }

        private async Task<OperationResult<bool>> ConvertirCarritoAPedido(PedidoDesdeCarritoDto carrito)
        {
            if (carrito == null)
                return OperationResult<bool>.Fail();

            if (carrito.Total <= 0)
                return OperationResult<bool>.Fail(
                    $"No se puede crear un pedido con total 0. Subtotal:{carrito.Subtotal}, Iva:{carrito.Iva}");


            if (string.IsNullOrWhiteSpace(carrito.Currency))
                return OperationResult<bool>.Fail();


            var pedido = PedidosFactory.CrearPedidoDesdeCarrito(carrito);
            var convertido = await _unitOfWork.PedidoRepository.ConvertirCarritoEnPedidoAsync(pedido);

            if (!convertido)
            {
                _logger.LogWarning(
                    "No se pudo convertir el carrito {PedidoId}: ya no estaba disponible (expiró o ya se procesó).",
                    carrito.Id);
                return OperationResult<bool>.Fail();
            }

            _logger.LogInformation(
                "Persistiendo pedido {PedidoId} -> Subtotal:{Subtotal} Iva:{Iva} Total:{Total} {Currency}",
                carrito.Id, carrito.Subtotal, carrito.Iva, carrito.Total, carrito.Currency);

            return OperationResult<bool>.Ok();
        }

        private async Task<CheckoutDto> PrepararCheckoutParaPagoPayPal(
            List<PreparePaymentDto> itemsDelCarrito,
            string moneda,
            DatosContactoCheckoutDto infoUsuario
        )
        {
            var itemsParaPayPal = new List<CheckoutItemDto>();
            decimal totalNeto = 0m;
            decimal totalImpuestos = 0m;

            foreach (var item in itemsDelCarrito)
            {
                var producto = await _unitOfWork.ProductRepository.ObtenerProductoPorIdAsync(item.ProductoId);
                if (producto == null)
                {
                    _logger.LogWarning(
                        "Producto {ProductoId} no encontrado; se omite del checkout de PayPal.", item.ProductoId);
                    continue;
                }

                var cantidad = item.Cantidad;
                var precioUnitario = Convert.ToDecimal(producto.Precio);
                var impuestoUnitario = CalculadoraFiscal.CalcularIvaUnitario(precioUnitario);

                totalNeto += precioUnitario * cantidad;
                totalImpuestos += impuestoUnitario * cantidad;

                itemsParaPayPal.Add(new CheckoutItemDto
                {
                    Name = producto.NombreProducto,
                    Description = producto.Descripcion,
                    Currency = moneda,
                    Price = precioUnitario,
                    Quantity = cantidad.ToString(),
                    Sku = producto.Descripcion,
                    TaxAmount = impuestoUnitario
                });
            }

            var totalFinal = totalNeto + totalImpuestos;

            string returnUrl = _urlService.GetPaypalReturnUrl();
            string cancelUrl = _urlService.GetPaypalCancelUrl();

            return new CheckoutDto
            {
                TotalAmount = totalFinal,
                Subtotal = totalNeto,
                Iva = totalImpuestos,
                Currency = moneda,
                Items = itemsParaPayPal,
                NombreCompleto = infoUsuario.NombreCompleto,
                ReturnUrl = returnUrl,
                CancelUrl = cancelUrl,
                Telefono = infoUsuario.Telefono,
                Ciudad = infoUsuario.Ciudad,
                CodigoPostal = infoUsuario.CodigoPostal,
                Line1 = infoUsuario.Line1,
                Line2 = infoUsuario.Line2
            };
        }

        private async Task<OperationResult<string>> ProcesarPagoPayPal(CheckoutDto checkout)
        {
            var createdPayment = await _paypalOrder.CreateOrderWithPaypalAsync(checkout);

            if (!createdPayment.Success)
                return OperationResult<string>.Fail(
                    createdPayment.Message ?? "Error al procesar el pago con PayPal");


            return OperationResult<string>.Ok(
                createdPayment.Data!.ApprovalUrl,
                "Redirigiendo a PayPal para completar el pago");
        }

        private async Task EliminarCarritosVaciosUsuario(int userId)
        {
            var carritosActivos = await _unitOfWork.CarritoRepository.ObtenerCarritosActivosAsync(userId);
            foreach (var carritoActivo in carritosActivos)
            {
                if (!carritoActivo.DetallePedido.Any())
                {
                    var eliminado = await _unitOfWork.PedidoRepository.EliminarCarritoAsync(carritoActivo);
                    if (eliminado.Success)
                        _logger.LogInformation("Carrito vacío eliminado para el usuario {UserId}, ID: {CarritoId}",
                            userId, carritoActivo.Id);
                    else
                        _logger.LogWarning("No se pudo eliminar el carrito vacío {CarritoId}: {Error}",
                            carritoActivo.Id, eliminado.Message);
                }
            }
        }

        public async Task<OperationResult<string>> ProcesarRembolsoAsync(
            PayPalOrderDetailsDto detalles,
            int usuarioActual,
            RefundFormDto form,
            int pedidoId,
            string emailCliente)
        {
            // Lista para almacenar los ítems de PayPal
            var paypalItems = new List<PayPalPaymentItems>();

            if (detalles.Items == null || !detalles.Items.Any())
                return OperationResult<string>.Fail("No se puede procesar el rembolso sin productos asociados");

            // Procesar items
            foreach (var item in detalles.Items)
            {
                paypalItems.Add(new PayPalPaymentItems
                {
                    PayPalId = detalles.OrderId,
                    ItemName = item.Name,
                    ItemSku = item.Sku!,
                    ItemPrice = item.UnitAmount,
                    ItemCurrency = item.Currency!,
                    ItemTax = item.Tax,
                    ItemQuantity = item.Quantity
                });
            }

            // PayPal puede no devolver aún un reembolso: no usar First() sin comprobar.
            var refundPayPal = detalles.Refunds.FirstOrDefault();
            if (refundPayPal is null || string.IsNullOrWhiteSpace(refundPayPal.InvoiceId))
                _logger.LogWarning(
                    "PayPal no devolvió InvoiceId para la orden {OrderId}; se registra vacío.",
                    detalles.OrderId);

            // Importe de la solicitud: lo cobrado menos lo ya reembolsado en PayPal.
            // Es lo que revisa el administrador; al aprobarse se sustituye por el real.
            var montoSolicitado = detalles.Captures.Sum(c => c.Amount)
                                  - detalles.Refunds.Sum(r => r.Amount);
            if (montoSolicitado <= 0)
                montoSolicitado = detalles.AmountTotal;

            // Crear el reembolso
            var rembolso = new LogRembolso
            {
                UsuarioId = usuarioActual,
                NumeroPedido = form.NumeroPedido,
                NombreCliente = form.NombreCliente,
                EmailCliente = emailCliente,
                FechaRembolso = form.FechaRembolso,
                EstadoRembolso = EstadoRembolso.EnRevision.ToString(),
                MotivoRembolso = form.MotivoRembolso,
                TipoRembolso = TipoRembolso.Total.ToString(),
                PedidoId = pedidoId,
                MontoRembolsado = montoSolicitado,
                Currency = detalles.AmountCurrency ?? "EUR",
                FechaCreacion =  DateTime.UtcNow,
                // Solicitud en revisión: aún no se ha devuelto el dinero.
                ReembolsoCompletado = false,
                RefundIdPayPal = refundPayPal?.InvoiceId ?? string.Empty

            };

            var guardado = await _paypalRepository.AgregarRembolsoAsync(rembolso);
            if (!guardado.Success)
                return OperationResult<string>.Fail(guardado.Message);

            var mapeo = paypalItems.Select(d =>
            {
                // La vista del email muestra estos importes: sin calcularlos saldrían a 0.
                var (subtotalSinIva, iva, totalConIva) =
                    CalculadoraFiscal.CalcularCosteProducto(d.ItemPrice, d.ItemQuantity);

                return new RefundItemsDto
                {
                    ItemName = d.ItemName,
                    ItemQuantity = d.ItemQuantity,
                    ItemCurrency = d.ItemCurrency,
                    ItemPrice = d.ItemPrice,
                    ItemSku = d.ItemSku,
                    PrecioUnitario = d.ItemPrice,
                    SubtotalSinIva = subtotalSinIva,
                    Iva = iva,
                    TotalConIva = totalConIva,
                };
            }).ToList();

            var emailRembolso = new EmailReembolsoAprobadoDto
            {
                NumeroPedido = rembolso.NumeroPedido,
                NombreCliente = rembolso.NombreCliente,
                EmailCliente = rembolso.EmailCliente,
                FechaRembolso = rembolso.FechaRembolso,
                CantidadADevolver = montoSolicitado,
                MotivoRembolso = rembolso.MotivoRembolso,
                Productos = mapeo
            };
            var enviado = await _emailService.EnviarEmailSolicitudRembolsoAsync(emailRembolso);
            if (!enviado.Success)
            {
                _logger.LogWarning("No se pudo enviar el email de reembolso: {Error}", enviado.Message);
                return  OperationResult<string>.Fail(enviado.Message);
            }
                

            return OperationResult<string>.Ok("Rembolso procesado con exito");
        }
    }
}