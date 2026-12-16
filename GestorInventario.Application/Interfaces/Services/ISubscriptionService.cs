using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Subcriptions;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface ISubscriptionService
    {
        Task<SubscriptionDto> CreateSubscriptionDetailAsync(PaypalSubscriptionDto subscriptionDetails, string planId);
        Task SaveUserSubscriptionAsync(SaveSubcriptionDto subscriptionDto);
        Task UpdateSubscriptionStatusAsync(string subscriptionId, EstadoSuscripcion estado);

    }
}
