using System.ComponentModel.DataAnnotations;

namespace GestorInventario.Domain.enums.Pedido
{
    public enum EstadoPedido
    {
        [Display(Name = "Entregado")]
        Entregado,

        [Display(Name = "Pagado")]
        Pagado,

        Enviado,
        Cancelado,
        [Display(Name = "Pendiente de pago")]
        Pendiente,

        [Display(Name = "Reembolso parcial")]
        RembolsoParcial,
        Rembolsado,
        [Display(Name = "Carrito")]
        Carrito
    }
}