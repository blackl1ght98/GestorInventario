using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Domain.Common;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

/// <summary>
/// Transforma un pedido y sus datos relacionados en el DTO que consume la vista.
/// No consulta ni guarda: el servicio le pasa todo lo necesario.
/// </summary>
public static class DetalleOrdenMapper
{
    public static DetallePedidoDto ToDto(
        Pedidos pedido,
        IEnumerable<DetallePedido> detalles,
        string? paymentId,
        Usuarios? pedidoUsuario)
    {
        var productos = detalles.Select(ToDetallePedidoDto).ToList();

        var (totalSinIva, totalIva, granTotal) = CalculadoraFiscal.CalcularTotales(
            detalles.Select(d => (d.Producto?.Precio ?? 0, d.Cantidad)));

        return new DetallePedidoDto
        {
            FechaPedido = pedido.FechaPedido,
            NombreCliente = pedidoUsuario?.NombreCompleto ?? "Cliente no registrado",
            NumeroPedido = pedido.NumeroPedido,
            EstadoPedido = pedido.EstadoPedido,
            Currency = pedido.Currency,
            DetallePedidoDtos = productos,
            TotalSinIva = totalSinIva,
            TotalIva = totalIva,
            Total = granTotal,
            PaymentId = paymentId,
            PedidoId = pedido.Id
        };
    }

    private static DetalleProductoDto ToDetallePedidoDto(DetallePedido d)
    {
        var precioUnitario = d.Producto?.Precio ?? 0;
        var (subtotalSinIva, iva, totalConIva) =
            CalculadoraFiscal.CalcularCosteProducto(precioUnitario, d.Cantidad);

        return new DetalleProductoDto
        {
            DetalleId = d.Id,
            NombreProducto = d.Producto?.NombreProducto ?? "Producto sin nombre",
            Descripcion = d.Producto?.Descripcion,
            Cantidad = d.Cantidad,
            PrecioUnitario = precioUnitario,
            SubtotalSinIva = subtotalSinIva,
            Iva = iva,
            Total = totalConIva,
            Rembolsado = d.Rembolsado
        };
    }
}
