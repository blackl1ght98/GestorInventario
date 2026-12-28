using System.Globalization;
using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Plans
{
    public class PlanService : IPlanService
    {
        private readonly IPaypalRepository _paypalRepository;
        private readonly IPaypalSubscriptionService _paypalSubscriptionService;
        private readonly ILogger<PlanService> _logger;

        public PlanService(IPaypalRepository paypalRepository, IPaypalSubscriptionService subscriptionService,
            ILogger<PlanService> logger)
        {
            _paypalRepository = paypalRepository;
            _paypalSubscriptionService = subscriptionService;
            _logger = logger;
        }

        public async Task<OperationResult<string>> GuardarDetallesPlanAsync(string planId, PlanDetailsDto planDetails)
        {
            // 1/3. Verificar si el plan ya existe.
            var existingPlan = await _paypalRepository.ObtenerPlanPorIdAsync(planId);

            if (existingPlan != null)
            {
                _logger.LogWarning("Plan duplicado {PlanId}; se omite la inserción", planId);
                return OperationResult<string>.Fail($"Ya existe un plan con ID {planId}");
            }

            // 2/3. Mapear y guardar, propagando el fallo de BD.
            var planDetail = PlanMapper.MapPayPalPlanToEntity(planId, planDetails);
            var guardado = await _paypalRepository.AgregarPlanAsync(planDetail);
            if (!guardado.Success)
                return OperationResult<string>.Fail(guardado.Message);

            // 3/3. Confirmar al llamador con un mensaje útil.
            _logger.LogInformation("Detalles del plan {PlanId} guardados", planId);
            return OperationResult<string>.Ok("Detalles del plan guardados correctamente");
        }

        public async Task ActualizarEstadoPlanAsync(string planId, string status)
        {
            // 1/2. Cargar el plan local: si no existe, PayPal ya se actualizó pero
            //      la copia local quedaría desactualizada sin que nadie lo sepa.
            var planDetails = await _paypalRepository.ObtenerPlanPorIdAsync(planId);
            if (planDetails is null)
            {
                _logger.LogWarning(
                    "No se encontró el plan {PlanId} en BD; su estado local queda desactualizado.", planId);
                return;
            }

            // 2/2. Actualizar estado local y registrar si falla la escritura.
            planDetails.Status = status;
            var resultado = await _paypalRepository.ActualizarPlanAsync(planDetails);
            if (!resultado.Success)
                _logger.LogError("No se pudo actualizar el estado del plan {PlanId} en BD: {Error}",
                    planId, resultado.Message);
        }

        private async Task<OperationResult<string>> GuardarActualizacionPrecioPlanAsync(PlanPriceUpdateResultDto planPriceUpdate)
        {
            if (planPriceUpdate == null)
                return OperationResult<string>.Fail();

            var planId = planPriceUpdate.PlanId;

            var planDetail = await _paypalRepository.ObtenerPlanPorIdAsync(planId);
            if (planDetail == null)
            {
                _logger.LogWarning("No se encontró el plan con ID {PlanId} en la base de datos.", planId);
                return OperationResult<string>.Fail();
            }

            // Tiene trial si en BD hay intervalo de prueba
            bool hasTrial = !string.IsNullOrEmpty(planDetail.TrialIntervalUnit);

            foreach (var pricingScheme in planPriceUpdate.PricingSchemes)
            {
                int sequence = pricingScheme.BillingCycleSequence;
                string priceValue = pricingScheme.Value;

                if (string.IsNullOrEmpty(priceValue))
                {
                    _logger.LogWarning(
                        "El precio del ciclo {Sequence} del plan {PlanId} es nulo o vacío.",
                        sequence, planId);
                    continue;
                }

                if (!decimal.TryParse(
                        priceValue,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out decimal price))
                {
                    _logger.LogWarning(
                        "No se pudo parsear el precio '{Price}' del ciclo {Sequence} del plan {PlanId}.",
                        priceValue, sequence, planId);
                    continue;
                }

                if (hasTrial && sequence == 1)
                {
                    planDetail.TrialFixedPrice = price;
                    _logger.LogInformation(
                        "Precio trial del plan {PlanId} actualizado a {Price}.", planId, price);
                }
                else if ((hasTrial && sequence == 2) || (!hasTrial && sequence == 1))
                {
                    planDetail.RegularFixedPrice = price;
                    _logger.LogInformation(
                        "Precio regular del plan {PlanId} actualizado a {Price}.", planId, price);
                }
                else
                {
                    _logger.LogWarning(
                        "Ciclo de facturación {Sequence} no válido para el plan {PlanId} (hasTrial={HasTrial}).",
                        sequence, planId, hasTrial);
                }
            }

            var guardado = await _paypalRepository.ActualizarPlanAsync(planDetail);
            if (!guardado.Success)
                return OperationResult<string>.Fail(guardado.Message);

            _logger.LogInformation(
                "Precios del plan {PlanId} actualizados correctamente en la base de datos.", planId);
            return OperationResult<string>.Ok("Precios del plan actualizados correctamente");
        }


        public async Task<OperationResult<string>> ActualizarPrecioPlanAsync(UpdatePlanPriceRequestDto request)
        {
            // Validar que el plan exista
            var plan = await _paypalRepository.ObtenerPlanPorIdAsync(request.PlanId);
            if (plan == null)
            {
                return OperationResult<string>.Fail($"No se encontró el plan con ID {request.PlanId}");
            }

            // Obtener los detalles del plan desde PayPal para verificar la moneda
            var planDetails = await _paypalSubscriptionService.ObtenerDetallesPlanAsync(request.PlanId);
            if (!planDetails.Success || planDetails.Data == null)
                return OperationResult<string>.Fail(planDetails.Message);

            string? planCurrency = planDetails.Data.BillingCycles
                ?.FirstOrDefault(c => c.PricingScheme?.FixedPrice?.CurrencyCode != null)
                ?.PricingScheme?.FixedPrice?.CurrencyCode;
            if (string.IsNullOrEmpty(planCurrency))
            {
                return OperationResult<string>.Fail("No se pudo determinar la moneda del plan.");
            }

            // Validar que la moneda solicitada coincida con la del plan
            if (request.Currency != planCurrency)
            {
                return OperationResult<string>.Fail(
                    $"La moneda {request.Currency} no coincide con la moneda del plan ({planCurrency}).");
            }

            // Llamar al servicio para actualizar el precio
            var result = await _paypalSubscriptionService.UpdatePricingPlanAsync(request.PlanId,
                request.TrialAmount, request.RegularAmount, request.Currency);
            if (!result.Success)
            {
                return OperationResult<string>.Fail(
                    $"No se ha podido actualizar el plan en este momento, intentelo de nuevo mas tarde. {result.Message}");
            }

            var guardado = await GuardarActualizacionPrecioPlanAsync(result.Data!);
            if (!guardado.Success)
                return OperationResult<string>.Fail(guardado.Message);

            return OperationResult<string>.Ok("Precio del plan actualizado con éxito.");
        }
    }
}