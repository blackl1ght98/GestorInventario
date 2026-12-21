using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Domain.Models;
using GestorInventario.ViewModels.Paypal;

namespace GestorInventario.Mappers;

public class PaypalSubscriptionMapper
{
    public static SubscriptionDetailViewModel ToViewModel(SubscriptionDto details)
    {
        if (details == null) return null;
        
        return new SubscriptionDetailViewModel
        {
            SubscriptionId = details.SubscriptionId,
            PlanId = details.PlanId,
            Status = details.Status.ToString(),
            SubscriberName = details.SubscriberName,
            SubscriberEmail = details.SubscriberEmail,
            PayerId = details.PayerId,
            StartDate = details.StartDate,
            StatusUpdateDate = details.StatusUpdateDate,
            NextBillingTime = details.NextBillingTime,
            LastPaymentTime = details.LastPaymentTime,
            FinalPaymentTime = details.FinalPaymentTime,
            OutstandingBalance = details.OutstandingBalance,
            OutstandingCurrency = details.OutstandingCurrency,
            LastPaymentAmount = details.LastPaymentAmount,
            LastPaymentCurrency = details.LastPaymentCurrency,
            TrialDays = details.TrialDays,
            CyclesCompleted = details.CyclesCompleted,
            CyclesRemaining = details.CyclesRemaining,
            TotalCycles = details.TotalCycles,
            MostrarCiclos = details.CyclesCompleted > 0 ||
                            details.CyclesRemaining > 0 ||
                            details.TotalCycles > 0 ||
                            details.TrialDays > 0,
            EnPeriodoPrueba = details.EnPeriodoPrueba,
        };
    }
}