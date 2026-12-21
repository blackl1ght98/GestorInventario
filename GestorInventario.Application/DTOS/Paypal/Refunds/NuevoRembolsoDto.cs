namespace GestorInventario.Application.DTOS.Paypal.Refunds;

/// <summary>
/// Datos para registrar un reembolso en el histórico (LogRembolso).
/// Lo construyen los flujos de reembolso parcial y total de RefundService.
/// </summary>
public record NuevoRembolsoDto
{
    public string NumeroPedido { get; init; } = string.Empty;
    public string NombreCliente { get; init; } = string.Empty;
    public string EmailCliente { get; init; } = string.Empty;
    public DateTime FechaRembolso { get; init; }
    public string MotivoRembolso { get; init; } = string.Empty;
    public string EstadoRembolso { get; init; } = string.Empty;
    public bool ReembolsoCompletado { get; init; }
    public int UsuarioId { get; init; }
    public int PedidoId { get; init; }
    public string RefundIdPayPal { get; init; } = string.Empty;
    public decimal MontoRembolsado { get; init; }
    public string Currency { get; init; } = string.Empty;
    public string TipoRembolso { get; init; } = string.Empty;
}
