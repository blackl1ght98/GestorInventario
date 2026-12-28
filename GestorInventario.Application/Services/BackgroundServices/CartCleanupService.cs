using GestorInventario.Application.Interfaces.BackgroundServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.BackgroundServices;

public class CartCleanupService : ICartCleanupService
{
    private readonly ICarritoRepository _carritoRepository;
    private readonly ILogger<CartCleanupService> _logger;
    private readonly IPedidoService _pedidoService;

    public CartCleanupService(
        ICarritoRepository carritoRepository,
        IPedidoService pedidoService,
        ILogger<CartCleanupService> logger)
    {
        _carritoRepository = carritoRepository;
        _pedidoService = pedidoService;
        _logger = logger;
    }

    public async Task<int> CleanupAbandonedCartsAsync(CancellationToken ct)
    {
        //  Buscar carritos activos con más de 24 horas de antigüedad
        var cutoff = DateTime.UtcNow.AddDays(-1);
        var abandonedCarts = await _carritoRepository.ObtenerCarritosAbandonadosAsync(cutoff);

        int totalRecuperados = 0;

        foreach (var carrito in abandonedCarts)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var resultado = await _pedidoService.EliminarPedidoAsync(carrito.Id);
                if (resultado.Success)
                    totalRecuperados++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error limpiando el carrito {CartId}", carrito.Id);
            }
        }

        return totalRecuperados;
    }
}