namespace GestorInventario.Application.DTOS.Paypal.Subcriptions;

public record SaveSubcriptionDto
{
    public int UserId { get; init; }
    public string SubscriptionId { get; init; } = string.Empty;
    public string SubscriberName { get; init; } = string.Empty;
    public string PlanId { get; init; } = string.Empty;
}
