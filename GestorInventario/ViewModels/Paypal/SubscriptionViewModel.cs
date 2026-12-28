namespace GestorInventario.ViewModels.Paypal;

public class SubscriptionViewModel
{
    public string SubscriptionId { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string PlanId { get; set; } = null!;
    public string SubscriberName { get; set; } = null!;

    public string SubscriberEmail { get; set; } = null!;
    public string PayerId { get; set; } = null!;
    public int? TrialIntervalCount { get; set; }
    public string? NombreCompleto { get; set; }
    
}