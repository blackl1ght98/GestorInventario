using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.BackgroundServices;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.BackgroundServices
{
    public class StockCheckService : IStockCheckService
    {
        private readonly IProductRepository _productRepository;
        private readonly IEmailService _emailService;
        private readonly IUserRepository _userRepository;
        private readonly ILogger<StockCheckService> _logger;
        private readonly ICallMeBotService _notificationService;

        /// <summary>Cantidad a partir de la cual un producto se considera con stock bajo.</summary>
        private const int UmbralStockBajo = 10;

        public StockCheckService(
            IProductRepository productRepository,
            IEmailService emailService,
            IUserRepository userRepository,
            ILogger<StockCheckService> logger,
            ICallMeBotService notificationService
        )
        {
            _productRepository = productRepository;
            _emailService = emailService;
            _userRepository = userRepository;
            _logger = logger;
            _notificationService = notificationService;
        }

        public async Task VerificarYNotificarStockBajoAsync(CancellationToken stoppingToken = default)
        {
            try
            {
                var adminEmails = await _userRepository
                    .ObtenerEmailsAdministradoresAsync(stoppingToken);

                if (!adminEmails.Any())
                {
                    _logger.LogWarning(
                        "No hay usuarios con rol Administrador en la base de datos para notificar stock.");
                    return;
                }

                _logger.LogInformation(
                    "Notificaciones de stock dirigidas a {Count} administrador(es).",
                    adminEmails.Count);


                var productos = _productRepository.ObtenerTodosLosProductos();
                var productosBajoStock = productos.Where(p => p.Cantidad < UmbralStockBajo).ToList();

                if (!productosBajoStock.Any())
                {
                    await _notificationService.SendWhatsAppNotificationAsync("No hay productos con el stock bajo");
                    _logger.LogInformation("No hay productos con stock bajo.");
                    return;
                }

                _logger.LogInformation(
                    "Detectados {Count} productos con stock bajo.",
                    productosBajoStock.Count);

                foreach (var producto in productosBajoStock)
                {
                    stoppingToken.ThrowIfCancellationRequested();

                    var lowStockData = new LowStockEmailData
                    {
                        NombreProducto = producto.NombreProducto,
                        Cantidad = producto.Cantidad
                    };

                    foreach (var email in adminEmails)
                    {
                        try
                        {
                            var enviado = await _emailService.SendLowStockEmailAsync(
                                new EmailDto { ToEmail = email },
                                lowStockData);

                            if (!enviado.Success)
                                _logger.LogWarning(
                                    "No se pudo notificar stock bajo de {Producto} a {Email}: {Error}",
                                    producto.NombreProducto, email, enviado.Message);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex,
                                "Fallo al notificar stock bajo de {Producto} a {Email}",
                                producto.NombreProducto, email);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Verificación de stock cancelada por token.");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error general en el servicio de notificación de stock.");
            }
        }
    }
}