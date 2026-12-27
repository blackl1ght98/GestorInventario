

namespace GestorInventario.ViewModels.Orders
{
    public class OrderDetailsViewmodel
    {
        public DateTime FechaPedido { get; set; }
        public string NombreCliente { get; set; } = null!;
        public string TrackingNumber { get; set; } = null!;
        public string Transportista { get; set; } = null!;
        public string NumeroPedido { get; set; } = null!;
        public string EstadoPedido { get; set; } = null!;
        public string Currency { get; set; } = null!;

        public List<DetallePedidoLineaViewModel> DetallePedido { get; set; } = null!;

        public decimal TotalSinIva { get; set; }
        public decimal TotalIva { get; set; }
        public decimal GranTotal { get; set; }
        public string? PaymentId { get; set; }
        public int PedidoId { get; set; }
    }
}
