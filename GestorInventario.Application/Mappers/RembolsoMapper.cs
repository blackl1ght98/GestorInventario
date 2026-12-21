using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.DTOS.Pedido;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class RembolsoMapper
{
    public static LogRembolso CrearRembolso(NuevoRembolsoDto nuevoRembolso)
    {
       
        return new LogRembolso
        {
            NumeroPedido = nuevoRembolso.NumeroPedido,
            NombreCliente = nuevoRembolso.NombreCliente,
            EmailCliente = nuevoRembolso.EmailCliente,
            FechaRembolso = nuevoRembolso.FechaRembolso,
            MotivoRembolso = nuevoRembolso.MotivoRembolso,
            EstadoRembolso = nuevoRembolso.EstadoRembolso,
            ReembolsoCompletado = nuevoRembolso.ReembolsoCompletado,
            UsuarioId = nuevoRembolso.UsuarioId,
            PedidoId = nuevoRembolso.PedidoId,
            RefundIdPayPal = nuevoRembolso.RefundIdPayPal,
            MontoRembolsado = nuevoRembolso.MontoRembolsado,
            Currency = nuevoRembolso.Currency,
            TipoRembolso = nuevoRembolso.TipoRembolso,
            FechaCreacion = DateTime.UtcNow,
            UsuarioQueRegistro = nuevoRembolso.UsuarioId,
        };
    }
    
}