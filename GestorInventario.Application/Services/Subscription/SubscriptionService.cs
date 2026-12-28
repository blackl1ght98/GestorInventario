
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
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
                if (plan is null)
                    throw new InvalidOperationException(
                        $"No se encontró el plan '{planId}' en la base de datos.");

                var detallesSuscripcion = SubscriptionMappers.MapPayPalSubscriptionToEntity(
                    subscriptionDetails,
                    plan);

                var existingSubscription = await _paypalRepository
                    .ObtenerSubscriptionIdAsync(subscriptionDetails.Id!);
                
                var dto = SubscriptionMappers.MapToDto(detallesSuscripcion,subscriptionDetails,plan.Id);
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


        public async Task SaveUserSubscriptionAsync(SaveSubscriptionDto subscriptionDto)
        {
            // Verificar si la relación ya existe
            var existingRelation =
                await _paypalRepository.ObtenerSuscripcionUsuarioAsync(subscriptionDto.UserId,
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