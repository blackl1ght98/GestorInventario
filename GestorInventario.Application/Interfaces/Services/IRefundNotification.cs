
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IRefundNotification
    {
        Task<OperationResult<string>> EnviarEmailNotificacionRembolsoAsync(int pedidoId, IEnumerable<int> detalleIdsReembolsados, decimal montoReembolsado, string motivo);
    }
}
