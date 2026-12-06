using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Rembolso;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.SendNotification.Email;
using GestorInventario.Domain.Common;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Notifications.SendNotification.Email
{
    public class RefundNotification: IRefundNotification
    {
       
        private readonly ILogger<RefundNotification> _logger;
        private readonly IOrderRepository _orderRepository;  
        private readonly IEmailService _emailService;
        private readonly IUserRepository _userRepository;
        private readonly IProductRepository _productRepository;
        public RefundNotification( ILogger<RefundNotification> logger, IOrderRepository order,  
            IEmailService email, IUserRepository userRepository, IProductRepository productRepository)
        {
        
            _logger = logger;
            _orderRepository = order;             
            _emailService = email;
            _userRepository = userRepository;
            _productRepository = productRepository;
        }




        public async Task<OperationResult<string>> EnviarEmailNotificacionRembolso(
      int pedidoId, IEnumerable<int> detalleIdsReembolsados, decimal montoReembolsado, string motivo)
        {
            try
            {
                var pedido = await _orderRepository.ObtenerPedidoPorIdAsync(pedidoId);

                if (pedido == null)
                {
                    _logger.LogWarning("No se encontró el order con ID {PedidoId}", pedidoId);
                    return OperationResult<string>.Fail("Pedido no encontrado");
                }

                pedido.DetallePedido = await _orderRepository.ObtenerDetallesPorPedidoAsync(pedidoId);
                var pedidoUsuario = await _userRepository.ObtenerUsuarioPorId(pedido.IdUsuario);

                var usuarioPedido = pedidoUsuario.Email ?? "Email no disponible";
                var nombreCliente = pedidoUsuario.NombreCompleto ?? "Cliente";

                // Solo las líneas que realmente se reembolsaron en ESTA operación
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
                    var (subtotalSinIva, iva, totalConIva) = CalculadoraFiscal.CalcularCosteProducto(precioUnitario, d.Cantidad);

                    return new PaypalPaymentItemDto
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

                await _emailService.EnviarNotificacionReembolsoAsync(correo);

                return OperationResult<string>.Ok("Correo de notificación de reembolso enviado correctamente");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar notificación de reembolso para el order ID {PedidoId}", pedidoId);
                return OperationResult<string>.Fail("Error al enviar el correo");
            }
        }


    }
}
