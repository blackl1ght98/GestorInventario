using GestorInventario.Application.Services.Common;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Factories;

public static class PedidosFactory
{
    public static Pedidos CrearCarrito(int userId)
    {
        return new Pedidos
        {
            IdUsuario = userId,
            NumeroPedido = GenerarNumPedido.GenerarNumeroPedido(),
            FechaPedido = DateTime.UtcNow,
            EstadoPedido = EstadoPedido.Carrito.ToString(),
            EsCarrito = true,
            Currency = "EUR"
        };
    }

    public static DetallePedido CrearDetalle(int pedidoId, int productoId, int cantidad)
    {
        return new DetallePedido
        {
            PedidoId = pedidoId,
            ProductoId = productoId,
            Cantidad = cantidad
        };
    }
}
