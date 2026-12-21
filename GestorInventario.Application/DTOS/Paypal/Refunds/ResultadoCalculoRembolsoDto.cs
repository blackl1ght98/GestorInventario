namespace GestorInventario.Application.DTOS.Paypal.Refunds;

/// <summary>
/// Resultado del cálculo de reembolso contra PayPal: importe que se reembolsará,
/// saldo disponible en la captura tras los reembolsos ya realizados y estado
/// resultante de la captura (REFUNDED / PARTIALLY_REFUNDED).
/// </summary>
public record ResultadoCalculoRembolsoDto
{
    public decimal MontoReembolso { get; init; }
    public decimal MontoDisponible { get; init; }
    public string Estado { get; init; } = string.Empty;
}
