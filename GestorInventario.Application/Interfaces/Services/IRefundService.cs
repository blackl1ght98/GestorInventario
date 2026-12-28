
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IRefundService
    {
       
        Task<OperationResult<(int pedidoId, int detalleId, decimal precioProducto, string motivo)>> RealizarRembolsoParcial(RefundPartialDto request);
        Task<OperationResult<RembolsoTotal>> EjecutarReembolsoTotalAsync( RefundTotalRequestDto request);
        Task<OperationResult<string>> RefundFormAsync(RefundFormDto form);

        Task<OperationResult<string>> EnviarEmailNotificacionRembolsoAsync(
            int pedidoId, IEnumerable<int> detalleIdsReembolsados, decimal montoReembolsado, string motivo);
    }
}
