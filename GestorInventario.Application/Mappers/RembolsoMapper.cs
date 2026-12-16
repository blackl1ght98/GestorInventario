using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class RembolsoMapper
{
    public static LogRembolso CrearRembolso(NewRefundDto newRefundDto)
    {
       
        return new LogRembolso
        {
            NumeroPedido = newRefundDto.NumeroPedido,
            NombreCliente = newRefundDto.NombreCliente,
            EmailCliente = newRefundDto.EmailCliente,
            FechaRembolso = newRefundDto.FechaRembolso,
            MotivoRembolso = newRefundDto.MotivoRembolso,
            EstadoRembolso = newRefundDto.EstadoRembolso,
            ReembolsoCompletado = newRefundDto.ReembolsoCompletado,
            UsuarioId = newRefundDto.UsuarioId,
            PedidoId = newRefundDto.PedidoId,
            RefundIdPayPal = newRefundDto.RefundIdPayPal,
            MontoRembolsado = newRefundDto.MontoRembolsado,
            Currency = newRefundDto.Currency,
            TipoRembolso = newRefundDto.TipoRembolso,
            FechaCreacion = DateTime.UtcNow,
            UsuarioQueRegistro = newRefundDto.UsuarioId,
        };
    }
    
}