using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Subcriptions;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.enums.Paypal;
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
                    detallesSuscripcion.Status.ToEstadoSuscripcion() == EstadoSuscripcion.ACTIVE &&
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
                    Status = subscriptionDetails.Status,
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


        public async Task SaveUserSubscriptionAsync(SaveSubcriptionDto subscriptionDto)
        {
            // Verificar si la relación ya existe
            var existingRelation =
                await _paypalRepository.ObtenerSubscricionUsuarioAsync(subscriptionDto.UserId,
                    subscriptionDto.SubscriptionId);

            if (existingRelation == null)
            {
                var userSubscription = SubscriptionMappers.MapToEntity(subscriptionDto);
                await _paypalRepository.AgregarSubscripcionUsuarioAsync(userSubscription);

                _logger.LogInformation(
                    "Relación UserSubscription creada para el usuario {UserId}, suscripción {Subscription}",
                    subscriptionDto.UserId, subscriptionDto.SubscriberName);
            }
        }

        public async Task UpdateSubscriptionStatusAsync(string subscriptionId, EstadoSuscripcion estado)
        {
            var subscription = await _paypalRepository.ObtenerSubscriptionIdAsync(subscriptionId);

            if (subscription == null)
            {
                _logger.LogWarning("No se encontró la suscripción {SubscriptionId}", subscriptionId);
                return;
            }

            var estadoActual = subscription.Status.ToEstadoSuscripcion();
            if (estadoActual is null)
            {
                _logger.LogWarning(
                    "Estado actual desconocido en la suscripción {SubscriptionId}: {CurrentStatus}",
                    subscriptionId, subscription.Status);
                return;
            }

            // Activar una suscripción ya activa es un no-op: no se escribe en BD.
            if (estado == EstadoSuscripcion.ACTIVE && estadoActual == EstadoSuscripcion.ACTIVE)
            {
                _logger.LogDebug("La suscripción {SubscriptionId} ya está activa", subscriptionId);
                return;
            }

            var transicionValida = estado switch
            {
                EstadoSuscripcion.ACTIVE => estadoActual is EstadoSuscripcion.APPROVED
                    or EstadoSuscripcion.SUSPENDED or EstadoSuscripcion.CANCELLED,
                EstadoSuscripcion.SUSPENDED => estadoActual == EstadoSuscripcion.ACTIVE,
                EstadoSuscripcion.CANCELLED => estadoActual is EstadoSuscripcion.ACTIVE
                    or EstadoSuscripcion.SUSPENDED,
                _ => false
            };

            if (!transicionValida)
            {
                _logger.LogWarning(
                    "Transición rechazada: suscripción {SubscriptionId} de {CurrentStatus} a {RequestedStatus}",
                    subscriptionId, estadoActual, estado);
                return;
            }

            subscription.Status = estado.ToString();
            await _paypalRepository.ActualizarDetallesSubscripcionAsync(subscription);

            _logger.LogInformation("Estado de la suscripción {SubscriptionId} actualizado a {Status}",
                subscriptionId, estado);
        }
    }
}