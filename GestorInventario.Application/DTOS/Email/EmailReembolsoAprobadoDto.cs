using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Refunds;

namespace GestorInventario.Application.DTOS.Email
{
    public record EmailReembolsoAprobadoDto
    {
        public required string NumeroPedido { get; init; }
        public required string NombreCliente { get; init; }
        public required string EmailCliente { get; init; }
        public DateTime? FechaRembolso { get; init; }
        public decimal CantidadADevolver { get; init; } 
        public required string MotivoRembolso { get; init; }
        public required List<RefundItemsDto> Productos { get; init; } // Lista de productos
        public bool EsReembolsoTotal { get; init; }
    }
}
