using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Pedido;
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

    public static void AplicarPagoConfirmado(Pedidos pedido, PaymentCapturedDto capture)
    {
        pedido.Total = capture.Total;
        pedido.Currency = capture.Currency;
        pedido.EstadoPedido = EstadoPedido.Pagado.ToString();
    }

    public static void AplicarInfoTracking(Pedidos pedido, string tracking, string carrier)
    {
        pedido.EstadoPedido = EstadoPedido.Enviado.ToString();
        pedido.TrackingNumber = tracking;
        pedido.UrlTracking = "URL NO ESPECIFICADA";
        pedido.Transportista = carrier;
    }
}
