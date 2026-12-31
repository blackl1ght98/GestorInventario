using System.ComponentModel.DataAnnotations;

namespace GestorInventario.Domain.enums.OrdenCompra
{
    /// <summary>
    /// Ciclo de vida de una orden de compra a proveedor. Se persiste como
    /// string en OrdenesCompra.Estado (convencion igual que EstadoPedido).
    /// Lo gobierna el ciclo: Pendiente -> ParcialRecibida -> Recibida,
    /// con Cancelada solo posible mientras no se haya recibido nada.
    /// </summary>
    public enum EstadoOrdenCompra
    {
        [Display(Name = "Pendiente")]
        Pendiente,

        [Display(Name = "Parcialmente recibida")]
        ParcialRecibida,

        [Display(Name = "Recibida")]
        Recibida,

        [Display(Name = "Cancelada")]
        Cancelada
    }
}
