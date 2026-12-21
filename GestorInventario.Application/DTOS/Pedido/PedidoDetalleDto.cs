namespace GestorInventario.Application.DTOS.Pedido;

/// <summary>
/// Detalle completo de un pedido: cabecera, líneas e importes agregados.
/// </summary>
public class PedidoDetalleDto
{
    public DateTime FechaPedido { get; set; }
    public string NombreCliente { get; set; }
    public string NumeroPedido { get; set; }
    public string EstadoPedido { get; set; }
    public string Currency { get; set; }
    public List<LineaPedidoDto> Lineas { get; set; } = new();
    public decimal TotalSinIva { get; set; }
    public decimal TotalIva { get; set; }
    public decimal Total { get; set; }
    public string? PaymentId { get; set; }
    public int PedidoId { get; set; }
}
