namespace GestorInventario.Application.DTOS.Paypal.Refunds
{
    public record RefundPartialDto
    {
        public int DetalleId { get; init; }
        public required string Currency { get; init; }
        public string Motivo { get; init; } = string.Empty;
    }
}
