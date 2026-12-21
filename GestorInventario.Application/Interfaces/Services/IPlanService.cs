
using GestorInventario.Application.DTOS.Paypal.Subcriptions;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPlanService
    {
        Task<OperationResult<string>> GuardarDetallesPlanAsync(string planId, PlanDetailsDto planDetails);
        Task ActualizarEstadoPlanAsync(string planId, string status);
        Task<OperationResult<string>> ActualizarPrecioPlanAsync(UpdatePlanPriceRequestDto request);
    }
}
