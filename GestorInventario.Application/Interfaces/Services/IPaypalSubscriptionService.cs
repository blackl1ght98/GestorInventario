using GestorInventario.Application.DTOS.Paypal.Subscriptions;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaypalSubscriptionService
    {
        Task<OperationResult<string>> CreateProductAsync(string productName, string productDescription, string productType, string productCategory);
        Task<OperationResult<string>> CreateSubscriptionPlanAsync(string productId, string planName, string description, decimal amount, string currency, string intervalUnit, int trialDays = 0, decimal trialAmount = 0.00m);
        Task<OperationResult<PlanDetailsDto>> ObtenerDetallesPlanAsync(string id);
        Task<OperationResult<ProductsPageDto>> GetProductsAsync(int page = 1, int pageSize = 10);

        Task<OperationResult<SubscriptionPlansPageDto>> GetSubscriptionPlansAsync(
            int page = 1, int pageSize = 6);
        Task<OperationResult<string>> EditarProductoAsync(string id, string name, string description);

        Task<OperationResult<PlanPriceUpdateResultDto>> UpdatePricingPlanAsync(
            string planId,
            decimal? trialAmount,
            decimal regularAmount,
            string currency);
        Task<OperationResult<string>> SubscribirseAsync(string id, string returnUrl, string cancelUrl, string planName);
        Task<OperationResult<PaypalSubscriptionDto>> ObtenerDetallesSuscripcionAsync(string subscriptionId);
        Task<OperationResult<(string planId, string planStatus)>> DesactivarPlanAsync(string planId);
        Task<OperationResult<(string planId, string planStatus)>> ActivarPlanAsync(string planId);
        Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> CancelarSuscripcionAsync(string subscriptionId, string reason);
        Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> SuspenderSuscripcionAsync(string subscriptionId, string reason);
        Task<OperationResult<(string subId, EstadoSuscripcion subStatus)>> ActivarSuscripcionAsync(string subscriptionId, string reason);
      
    }
}
