using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class RembolsoMapper
{
    public static Rembolso CrearRembolso(NewRefundDto newRefundDto)
    {
        return new Rembolso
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
        };
    }
    
}