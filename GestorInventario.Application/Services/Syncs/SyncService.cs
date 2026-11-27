using GestorInventario.Shared.Utilities;
using System.Globalization;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal.Subscriptions;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;

namespace GestorInventario.Application.Services.Syncs
{
    public class SyncService : ISyncService
    {
        private readonly IPaypalSubscriptionService _paypalSubscriptionService;
        private readonly IPaypalRepository _paypalRepository;

        public SyncService(IPaypalSubscriptionService paypalSubscriptionService, IPaypalRepository paypalRepository)
        {
            _paypalSubscriptionService = paypalSubscriptionService;
            _paypalRepository = paypalRepository;
        }

        public async Task<OperationResult<int>> SyncPlansFromPayPalAsync(int pagina)
        {
            var result = await _paypalSubscriptionService.GetSubscriptionPlansAsync(pagina, 10);
            if (!result.Success)
                return OperationResult<int>.Fail(result.Message);

            var planesPayPal = result.Data;
            int actualizados = 0;
            int creados = 0;

            foreach (var planDto in planesPayPal.Plans)
            {
                var existingPlan = await _paypalRepository.ObtenerPlanPorIdAsync(planDto.Id);
                if (existingPlan is null)
                    continue;

                if (PayPalPlanMapper.HasChanges(existingPlan, planDto))
                {
                    PayPalPlanMapper.ApplyToExistingPlan(existingPlan, planDto);
                    await _paypalRepository.ActualizarPlanAsync(existingPlan);
                    actualizados++;
                }
            }

            return OperationResult<int>.Ok(
                actualizados + creados,
                $"Sincronización completada. {actualizados} actualizado(s), {creados} creado(s).");
        }
    }
}