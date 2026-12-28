using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Infrastructure.ExternalServices.Response;

namespace GestorInventario.Infrastructure.Mappers;

public static class SubscriptionDetailsMapper
{
    public static PaypalSubscriptionDto ToDto(PaypalSubscriptionResponse response)
    {
        // Json.NET no exige los miembros 'required' al deserializar: si PayPal devuelve
        // una respuesta incompleta, estos objetos llegan null en runtime pese al tipo.
        // Se validan aquí para fallar con un mensaje claro en vez de un NRE genérico.
        if (response.Subscriber is null || response.BillingInfo is null)
            throw new InvalidOperationException(
                "La respuesta de PayPal no contiene los datos del suscrito ni de facturación.");

        if (response.BillingInfo.OutstandingBalance is null
            || response.BillingInfo.LastPayment is null
            || response.BillingInfo.LastPayment.Amount is null)
            throw new InvalidOperationException(
                "La información de facturación de PayPal está incompleta.");

        return new PaypalSubscriptionDto
        {
            Id = response.Id,
            PlanId = response.PlanId,
            Status = response.Status,
            StartTime = response.StartTime,
            StatusUpdateTime = response.StatusUpdateTime,
            Subscriber = new SubscriberDto
            {
                EmailAddress = response.Subscriber.EmailAddress,
                Name = new NameDto
                {
                    GivenName = response.Subscriber.Name.GivenName,
                    Surname = response.Subscriber.Name.Surname
                },
                PayerId = response.Subscriber.PayerId,

            },
            BillingInfo = new BillingInfoDto
            {
                OutstandingBalance = new AmountDto
                {
                    Value = response.BillingInfo.OutstandingBalance.Value,
                    CurrencyCode = response.BillingInfo.OutstandingBalance.CurrencyCode

                },
                NextBillingTime = response.BillingInfo.NextBillingTime,
                LastPayment = new LastPaymentDto
                {
                    Time =  response.BillingInfo.LastPayment.Time,
                    Amount = new AmountDto
                    {
                        Value = response.BillingInfo.LastPayment.Amount.Value,
                        CurrencyCode = response.BillingInfo.LastPayment.Amount.CurrencyCode
                    }
                },
                
                FinalPaymentTime = response.BillingInfo.FinalPaymentTime,
                CycleExecutions = response.BillingInfo.CycleExecutions?.Select(c => new CycleExecutionDto
                {
                    CyclesCompleted = c.CyclesCompleted,
                    CyclesRemaining = c.CyclesRemaining,
                    TotalCycles = c.TotalCycles
                }).ToList() ?? new List<CycleExecutionDto>()
            }

        };
    }
}