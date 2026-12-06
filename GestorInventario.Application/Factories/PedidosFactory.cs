using GestorInventario.Application.DTOS.Orders;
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

    

    /// <summary>
    /// Construye los valores del pedido a partir del carrito sin cargar la
    /// entidad desde la base de datos. Se usa con el UPDATE condicional para
    /// que la conversión sea atómica frente a la limpieza de carritos.
    /// </summary>
    public static Pedidos CrearPedidoDesdeCarrito(int carritoId, ConvertShopCartToOrderDto carrito)
    {
        return new Pedidos
        {
            Id = carritoId,
            NumeroPedido = GenerarNumPedido.GenerarNumeroPedido(),
            FechaPedido = DateTime.UtcNow,
            EstadoPedido = EstadoPedido.Pendiente.ToString(),
            EsCarrito = false,
            Subtotal = carrito.Subtotal,
            Iva = carrito.Iva,
            Total = carrito.Total,
            Currency = carrito.Currency
        };
    }
}
