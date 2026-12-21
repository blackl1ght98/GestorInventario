using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.Common;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Notifications.SendNotification.Email
{
    public class RefundNotification: IRefundNotification
    {
       
        private readonly ILogger<RefundNotification> _logger;
        private readonly IPedidoRepository _pedidoRepository;  
        private readonly IEmailService _emailService;
        private readonly IUserRepository _userRepository;
        private readonly IProductRepository _productRepository;
        public RefundNotification( ILogger<RefundNotification> logger, IPedidoRepository pedido,  
            IEmailService email, IUserRepository userRepository, IProductRepository productRepository)
        {
        
            _logger = logger;
            _pedidoRepository = pedido;             
            _emailService = email;
            _userRepository = userRepository;
            _productRepository = productRepository;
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
                    var (subtotalSinIva, iva, totalConIva) = CalculadoraFiscal.CalcularCosteProducto(precioUnitario, d.Cantidad);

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

                await _emailService.EnviarNotificacionRembolsoAsync(correo);

                return OperationResult<string>.Ok("Correo de notificación de reembolso enviado correctamente");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar notificación de reembolso para el pedido ID {PedidoId}", pedidoId);
                return OperationResult<string>.Fail("Error al enviar el correo");
            }
        }


    }
}
