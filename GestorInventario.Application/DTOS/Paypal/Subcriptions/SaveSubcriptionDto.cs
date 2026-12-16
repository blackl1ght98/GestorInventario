namespace GestorInventario.Application.DTOS.Paypal.Subcriptions;

public class SaveSubcriptionDto
{
    public int UserId { get; set; }
    public string SubscriptionId { get; set; }
    public string SubscriberName { get; set; }
    public string PlanId { get; set; }
    
}