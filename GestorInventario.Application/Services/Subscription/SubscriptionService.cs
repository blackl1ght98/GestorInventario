using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.Models;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Subscription
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly IPaypalRepository _paypalRepository;
        private readonly ILogger<SubscriptionService> _logger;

        public SubscriptionService(IPaypalRepository paypalRepository, ILogger<SubscriptionService> logger)
        {
            _paypalRepository = paypalRepository;
            _logger = logger;
        }

        public async Task<SubscriptionDto> CreateSubscriptionDetailAsync(PaypalSubscriptionDto subscriptionDetails,
            string planId)
        {
            try
            {
                var plan = await _paypalRepository.ObtenerPlanPorIdAsync(planId);

                var detallesSuscripcion = SubscriptionMappers.MapPayPalSubscriptionToEntity(
                    subscriptionDetails,
                    plan);
                
                var existingSubscription = await _paypalRepository
                    .ObtenerSubscriptionIdAsync(subscriptionDetails.Id);
                int trialIntervalCount = detallesSuscripcion.TrialIntervalCount ?? 0;
                int trialTotalCycles = detallesSuscripcion.TrialTotalCycles ?? 0;
                int trialDays = trialIntervalCount > 0 ? trialIntervalCount * trialTotalCycles : 0;

                // Lógica de negocio: Determinar si está en período de prueba activo
                bool enPeriodoPruebaActivo =
                    detallesSuscripcion.Status == "ACTIVE" &&
                    detallesSuscripcion.NextBillingTime.HasValue &&
                    DateTime.UtcNow < detallesSuscripcion.NextBillingTime.Value &&
                    detallesSuscripcion.LastPaymentTime <= new DateTime(1900, 1, 1);
                var dto = new SubscriptionDto
                {
                    SubscriberName = detallesSuscripcion.SubscriberName,
                    SubscriptionId = detallesSuscripcion.SubscriptionId,
                    PlanId = plan.Id,
                    CyclesCompleted = detallesSuscripcion.CyclesCompleted,
                    CyclesRemaining = detallesSuscripcion.CyclesRemaining,
                    Status = detallesSuscripcion.Status,
                    SubscriberEmail = detallesSuscripcion.SubscriberEmail,
                    PayerId = detallesSuscripcion.PayerId,
                    StartDate = detallesSuscripcion.StartTime,
                    EnPeriodoPrueba = enPeriodoPruebaActivo,
                    FinalPaymentTime = detallesSuscripcion.FinalPaymentTime,
                    LastPaymentAmount = detallesSuscripcion.LastPaymentAmount,
                    LastPaymentCurrency = detallesSuscripcion.LastPaymentCurrency,
                    LastPaymentTime = detallesSuscripcion.LastPaymentTime,
                    MostrarCiclos = detallesSuscripcion.CyclesCompleted > 0 ||
                                    detallesSuscripcion.CyclesRemaining > 0 ||
                                    detallesSuscripcion.TotalCycles > 0 ||
                                    trialDays > 0,
                    NextBillingTime = detallesSuscripcion.NextBillingTime,
                    OutstandingBalance = detallesSuscripcion.OutstandingBalance,
                    OutstandingCurrency = detallesSuscripcion.OutstandingCurrency,
                    StatusUpdateDate = detallesSuscripcion.StatusUpdateTime,
                    TotalCycles = detallesSuscripcion.TotalCycles,
                    TrialDays = trialDays
                };
                if (existingSubscription is null)
                {
                    await _paypalRepository.AgregarDetallesSubscripcionAsync(detallesSuscripcion);
                    _logger.LogInformation("Suscripción creada: {SubscriptionId}",
                        subscriptionDetails.Id);
                    return dto;
                }

                // Si no hay cambios, salimos sin escribir en BD .
                var hasChanges = SubscriptionMappers.TryUpdateFromPayPal(
                    existingSubscription, detallesSuscripcion);
                if (!hasChanges)
                {
                    _logger.LogDebug("Suscripción sin cambios: {SubscriptionId}",
                        subscriptionDetails.Id);
                    return dto;
                }

                await _paypalRepository.ActualizarDetallesSubscripcionAsync(existingSubscription);

                return dto;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear detalles de suscripción para planId {PlanId}", planId);
                throw;
            }
        }

       

        public async Task SaveUserSubscriptionAsync(int userId, string subscriptionId, string subscriberName,
            string planId)
        {
            // Verificar si la relación ya existe
            var existingRelation = await _paypalRepository.ObtenerSubscricionUsuarioAsync(userId, subscriptionId);

            if (existingRelation == null)
            {
                var userSubscription = new UserSubscription
                {
                    UserId = userId,
                    SubscriptionId = subscriptionId,
                    NombreSusbcriptor = subscriberName,
                    PaypalPlanId = planId
                };

                await _paypalRepository.AgregarSubscripcionUsuarioAsync(userSubscription);

                _logger.LogInformation(
                    $"Relación UserSubscription creada para usuario {userId}, suscripción {subscriptionId}");
            }
        }

        public async Task UpdateSubscriptionStatusAsync(string subscriptionId, string status)
        {
            var subscription = await _paypalRepository.ObtenerSubscriptionIdAsync(subscriptionId);

            if (subscription == null)
            {
                _logger.LogWarning($"No se encontró la suscripción con ID {subscriptionId}");
                return;
            }


            if (status == "ACTIVE" && subscription.Status != "CANCELLED" && subscription.Status != "SUSPENDED")
            {
                _logger.LogInformation(
                    $"No se puede activar la suscripción {subscriptionId} porque no está en estado CANCELLED o SUSPENDED (estado actual: {subscription.Status})");
                return;
            }

            else if (status == "SUSPENDED" && subscription.Status != "ACTIVE")
            {
                _logger.LogInformation(
                    $"No se puede suspender la suscripción {subscriptionId} porque no está en estado ACTIVE (estado actual: {subscription.Status})");
                return;
            }

            else if (status == "CANCELLED" && subscription.Status != "ACTIVE" && subscription.Status != "SUSPEND")
            {
                _logger.LogInformation(
                    $"No se puede cancelar la suscripción {subscriptionId} porque no está en estado ACTIVE o SUSPEND (estado actual: {subscription.Status})");
                return;
            }

            subscription.Status = status;
            await _paypalRepository.ActualizarDetallesSubscripcionAsync(subscription);

            _logger.LogInformation($"Estado de la suscripción {subscriptionId} actualizado a {status}");
        }
    }
}