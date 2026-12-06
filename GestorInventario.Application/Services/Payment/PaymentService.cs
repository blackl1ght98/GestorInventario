
using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.DTOS.Checkout;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Orders;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Rembolso;
using GestorInventario.Application.DTOS.User;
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

        public async Task<OperationResult<string>> Pagar(string moneda, int userId)
        {
            // 1. Info usuario
            var result = await ValidarUsuarioYObtenerInfo();
            if (!result.Success)
                return OperationResult<string>.Fail(result.Message);

            var infoUsuario = result.Data;

            // 2. Validar shopCart
            var resultado = await ValidarCarritoYObtenerItems(userId);
            if (!resultado.Success)
                return OperationResult<string>.Fail(resultado.Message);

            var carrito = resultado.Data.Carrito;
            var itemsDelCarrito = resultado.Data.Items;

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

            // 4. ✅ Convertir shopCart a order PERSISTIENDO los totales calculados
            var shopCart = new ConvertShopCartToOrderDto
            {
                Id = carrito.Id,
                Currency = checkout.Currency,
                Iva = checkout.Iva,
                Subtotal = checkout.Subtotal,
                Total = checkout.TotalAmount,
            };
            var convertido = await ConvertirCarritoAPedido(shopCart);
            if (!convertido)
                return OperationResult<string>.Fail(
                    "El carrito ha expirado o ya fue procesado. Vuelve a añadir los productos.");

            // 5. Procesar pago con PayPal
            var approvalUrl = await ProcesarPagoPayPal(checkout);

            if (!approvalUrl.Success)
                return OperationResult<string>.Fail(approvalUrl.Message);

            // 6. Limpiar
            await EliminarCarritosVaciosUsuario(userId);

            return OperationResult<string>.Ok(approvalUrl.Data, "redirigiendo...");
        }

        public async Task<OperationResult<string>> ReintentarPago(int pedidoId)
        {
            var pedido = await _unitOfWork.OrderRepository.ObtenerPedidoPorIdAsync(pedidoId);
            if (pedido == null)
                return OperationResult<string>.Fail();

            if (pedido.EstadoPedido != EstadoPedido.Pendiente.ToString())
                return OperationResult<string>.Fail("El order no está pendiente de pago.");
            
            if (pedido.EstadoPedido == EstadoPedido.Cancelado.ToString())
            {
                return OperationResult<string>.Fail("No puedes pagar un pedido ya cancelado");
            }

            var itemsPedido = await _unitOfWork.OrderRepository.ObtenerDetallesPedidoAsync(pedidoId);
            if (!itemsPedido.Any())
                return OperationResult<string>.Fail("El order no tiene items.");


            var result = await ValidarUsuarioYObtenerInfo();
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
                result.Data);


            checkout.Subtotal = pedido.Subtotal;
            checkout.Iva = pedido.Iva;
            checkout.TotalAmount = pedido.Total;


            var approvalUrl = await ProcesarPagoPayPal(checkout);
            if (!approvalUrl.Success)
                return OperationResult<string>.Fail(approvalUrl.Message);


            return OperationResult<string>.Ok(approvalUrl.Data, "Redirigiendo...");
        }

        private async Task<OperationResult<InfoUsuarioDto>> ValidarUsuarioYObtenerInfo()
        {
            var usuarioId = _currentUserAccessor.GetCurrentUserId();
            var usuarioActual = await _unitOfWork.UserRepository.ObtenerUsuarioPorId(usuarioId);
            if (usuarioActual == null)
            {
                return OperationResult<InfoUsuarioDto>.Fail();
            }

            var infoUsuario = new InfoUsuarioDto
            {
                NombreCompletoUsuario = usuarioActual.NombreCompleto ?? "Nombre no facilitado",
                Telefono = usuarioActual.Telefono ?? "Telefono no facilitado",
                CodigoPostal = usuarioActual.CodigoPostal,
                Ciudad = usuarioActual.Ciudad ?? "Ciudad no facilitado",
                Line1 = usuarioActual.Direccion.Split(",")[0].Trim(),
                Line2 = usuarioActual.Direccion.Split(",").Length > 1
                    ? usuarioActual.Direccion.Split(",")[1].Trim()
                    : ""
            };

            return OperationResult<InfoUsuarioDto>.Ok(infoUsuario);
        }

        private async Task<OperationResult<CarritoConItemsDto>> ValidarCarritoYObtenerItems(int userId)
        {
            var carrito = await _unitOfWork.ShopCartRepository.ObtenerCarritoUsuario(userId);

            if (carrito == null)
            {
                return OperationResult<CarritoConItemsDto>.Fail("No se encontró un shopCart para el usuario.");
            }

            var itemsDelCarrito = await _unitOfWork.ShopCartRepository.ObtenerItemsDelCarritoUsuario(carrito.Id);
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
        private async Task<bool> ConvertirCarritoAPedido(ConvertShopCartToOrderDto carrito)
        {
            if (carrito == null)
                throw new ArgumentNullException(nameof(carrito));

            if (carrito.Total <= 0)
                throw new InvalidOperationException(
                    $"No se puede crear un order con total 0. Subtotal:{carrito.Subtotal}, Iva:{carrito.Iva}");

            if (string.IsNullOrWhiteSpace(carrito.Currency))
                throw new InvalidOperationException("La moneda es obligatoria para crear el order.");

            // Reclamo atómico: la conversión solo se aplica si el carrito sigue
            // siendo carrito (EsCarrito = 1). Así la limpieza y el pago no pueden
            // ganar los dos: el que llegue segundo actualiza 0 filas.
            var pedido = PedidosFactory.CrearPedidoDesdeCarrito(carrito.Id, carrito);
            var convertido = await _unitOfWork.OrderRepository.ConvertirCarritoEnPedidoAsync(pedido);

            if (!convertido)
            {
                _logger.LogWarning(
                    "No se pudo convertir el carrito {PedidoId}: ya no estaba disponible (expiró o ya se procesó).",
                    carrito.Id);
                return false;
            }

            _logger.LogInformation(
                "Persistiendo order {PedidoId} -> Subtotal:{Subtotal} Iva:{Iva} Total:{Total} {Currency}",
                carrito.Id, carrito.Subtotal, carrito.Iva, carrito.Total, carrito.Currency);

            return true;
        }

        private async Task<CheckoutDto> PrepararCheckoutParaPagoPayPal(
            List<PreparePaymentDto> itemsDelCarrito,
            string moneda,
            InfoUsuarioDto infoUsuario
        )
        {
            var itemsParaPayPal = new List<ItemModelDto>();
            decimal totalNeto = 0m;
            decimal totalImpuestos = 0m;

            foreach (var item in itemsDelCarrito)
            {
                var producto = await _unitOfWork.ProductRepository.ObtenerProductoPorIdAsync(item.ProductoId);
                if (producto == null) continue;

                var cantidad = item.Cantidad;
                var precioUnitario = Convert.ToDecimal(producto.Precio);
                var impuestoUnitario = CalculadoraFiscal.CalcularIvaUnitario(precioUnitario);

                totalNeto += precioUnitario * cantidad;
                totalImpuestos += impuestoUnitario * cantidad;

                itemsParaPayPal.Add(new ItemModelDto
                {
                    Name = producto.NombreProducto,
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
                NombreCompleto = infoUsuario.NombreCompletoUsuario,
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
            var paypalRequest = new CheckoutDto
            {
                Currency = checkout.Currency,
                NombreCompleto = checkout.NombreCompleto,
                Line1 = checkout.Line1,
                Line2 = checkout.Line2,
                Ciudad = checkout.Ciudad,
                CodigoPostal = checkout.CodigoPostal,
                ReturnUrl = checkout.ReturnUrl,
                CancelUrl = checkout.CancelUrl,
                TotalAmount = checkout.TotalAmount,
                Telefono = checkout.Telefono,
                Subtotal = checkout.Subtotal,
                Iva = checkout.Iva,
                Items = checkout.Items.Select(i => new ItemModelDto
                {
                    Name = i.Name,
                    Description = i.Sku,
                    Price = i.Price,
                    Quantity = i.Quantity,
                    Currency = i.Currency,
                    Sku = i.Sku,
                    TaxAmount = i.TaxAmount,
                }).ToList()
            };

            var createdPayment = await _paypalOrder.CreateOrderWithPaypalAsync(paypalRequest);

            if (!createdPayment.Success)
                return OperationResult<string>.Fail(
                    createdPayment.Message ?? "Error al procesar el pago con PayPal");

            // Si más adelante quieres guardar el OrderId antes de redirigir:
            // var orderId = createdPayment.Data.OrderId;

            return OperationResult<string>.Ok(
                createdPayment.Data.ApprovalUrl,
                "Redirigiendo a PayPal para completar el pago");
        }

        private async Task EliminarCarritosVaciosUsuario(int userId)
        {
            var carritosActivos = await _unitOfWork.ShopCartRepository.ObtenerCarritosActivosAsync(userId);
            foreach (var carritoActivo in carritosActivos)
            {
                if (!carritoActivo.DetallePedido.Any())
                {
                    await _unitOfWork.OrderRepository.EliminarCarritoAsync(carritoActivo);
                    _logger.LogInformation($"Carrito vacío eliminado para el usuario {userId}, ID: {carritoActivo.Id}");
                }
            }
        }

        public async Task<OperationResult<string>> ProcesarRembolso(
            PayPalOrderDetailsDto detalles,
            int usuarioActual,
            RefundDto form,
            int pedidoId,
            string emailCliente)
        {
            // Lista para almacenar los ítems de PayPal
            var paypalItems = new List<PayPalPaymentItems>();
            if (paypalItems == null || !paypalItems.Any())
                return OperationResult<string>.Fail("No hay ítems para el seguimiento");
            // Procesar items
            foreach (var item in detalles.Items)
            {
                paypalItems.Add(new PayPalPaymentItems
                {
                    PayPalId = detalles.OrderId,
                    ItemName = item.Name,
                    ItemSku = item.Sku,
                    ItemPrice = item.UnitAmount,
                    ItemCurrency = item.Currency,
                    ItemTax = item.Tax,
                    ItemQuantity = item.Quantity
                });
            }

            // Crear el reembolso
            var rembolso = new Rembolso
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
            };

            await _paypalRepository.AgregarRembolsoAsync(rembolso);

            var mapeo = paypalItems.Select(d =>
            {
                return new PaypalPaymentItemDto
                {
                    ItemName = d.ItemName,
                    ItemQuantity = d.ItemQuantity,
                    ItemCurrency = d.ItemCurrency,
                    ItemPrice = d.ItemPrice,
                    ItemSku = d.ItemSku,
                };
            }).ToList();

            var emailRembolso = new EmailReembolsoAprobadoDto
            {
                NumeroPedido = rembolso.NumeroPedido,
                NombreCliente = rembolso.NombreCliente,
                EmailCliente = rembolso.EmailCliente,
                FechaRembolso = rembolso.FechaRembolso,
                MotivoRembolso = rembolso.MotivoRembolso,
                Productos = mapeo
            };
            await _emailService.EnviarEmailSolicitudRembolso(emailRembolso);

            if (!paypalItems.Any())
            {
                _logger.LogError(
                    $"No se encontraron ítems en PurchaseUnits para el reembolso del order {form.NumeroPedido}.");
                return OperationResult<string>.Fail("No se puede procesar el rembolso sin items asociados");
            }

            return OperationResult<string>.Ok("Rembolso procesado con exito");
        }
    }
}