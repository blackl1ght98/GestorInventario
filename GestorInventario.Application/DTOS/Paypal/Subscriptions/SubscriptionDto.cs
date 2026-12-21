using GestorInventario.Domain.enums.Paypal;

namespace GestorInventario.Application.DTOS.Paypal.Subscriptions;

public record SubscriptionDto
{
    // Datos básicos
    public string SubscriptionId { get; init; } = string.Empty;
    public string PlanId { get; init; } = string.Empty;
    public EstadoSuscripcion Status { get; init; }
    public string SubscriberName { get; init; } = string.Empty;
    public string SubscriberEmail { get; init; } = string.Empty;
    public string PayerId { get; init; } = string.Empty;

    // Fechas ya calculadas
    public DateTime StartDate { get; init; }
    public DateTime StatusUpdateDate { get; init; }
    public DateTime? NextBillingTime { get; init; }
    public DateTime? LastPaymentTime { get; init; }
    public DateTime FinalPaymentTime { get; init; }

    // Facturación
    public decimal? OutstandingBalance { get; init; }
    public string? OutstandingCurrency { get; init; }
    public decimal? LastPaymentAmount { get; init; }
    public string? LastPaymentCurrency { get; init; }

    // Ciclos ya calculados
    public int TrialDays { get; init; }
    public int? CyclesCompleted { get; init; }
    public int? CyclesRemaining { get; init; }
    public int? TotalCycles { get; init; }
    public bool MostrarCiclos { get; init; }
    public bool EnPeriodoPrueba { get; init; }
}
