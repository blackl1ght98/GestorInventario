
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Domain.enums.Paypal;


namespace GestorInventario.Application.Interfaces.Services
{
    public interface ISubscriptionService
    {
        Task<SubscriptionDto> CreateSubscriptionDetailAsync(PaypalSubscriptionDto subscriptionDetails, string planId);
        Task SaveUserSubscriptionAsync(SaveSubscriptionDto subscriptionDto);
        Task UpdateSubscriptionStatusAsync(string subscriptionId, EstadoSuscripcion estado);

    }
}
