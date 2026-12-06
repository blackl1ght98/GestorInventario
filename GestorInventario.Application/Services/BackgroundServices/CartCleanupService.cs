using GestorInventario.Application.Interfaces.BackgroundServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.BackgroundServices;

public class CartCleanupService : ICartCleanupService
{
    private readonly IShopCartRepository _shopCartRepository;
 
    private readonly ILogger<CartCleanupService> _logger;
    private readonly IOrderService _orderService;
    public CartCleanupService(
        IShopCartRepository shopCartRepository,
        IOrderService  orderService,
        ILogger<CartCleanupService> logger)
    {
        _shopCartRepository = shopCartRepository;
        _orderService = orderService;
        _logger = logger;
    }

    public async Task<int> CleanupAbandonedCartsAsync(CancellationToken ct)
    {
        // 1. Buscar carritos activos con más de 24 horas de antigüedad
        var cutoff = DateTime.UtcNow.AddDays(-1);
        var abandonedCarts = await _shopCartRepository.ObtenerCarritosAbandonadosAsync(cutoff);

        int totalRecuperados = 0;

        foreach (var carrito in abandonedCarts)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var resultado = await _orderService.EliminarPedido(carrito.Id);
                if (resultado.Success)
                    totalRecuperados++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando el shopCart {CartId}", carrito.Id);
            }
        }
        return totalRecuperados;
    }
}