using GestorInventario.Shared.Utilities;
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

            var planesPayPal = result.Data!;
            int actualizados = 0;

            foreach (var planDto in planesPayPal.Plans)
            {
                var existingPlan = await _paypalRepository.ObtenerPlanPorIdAsync(planDto.Id);
                if (existingPlan is null)
                    continue;

                if (PayPalPlanMapper.HasChanges(existingPlan, planDto))
                {
                    PayPalPlanMapper.ApplyToExistingPlan(existingPlan, planDto);
                    var actualizado = await _paypalRepository.ActualizarPlanAsync(existingPlan);
                    if (!actualizado.Success)
                        return OperationResult<int>.Fail(actualizado.Message);

                    actualizados++;
                }
            }

            return OperationResult<int>.Ok(
                actualizados,
                $"Sincronización completada. {actualizados} actualizado(s).");
        }
    }
}