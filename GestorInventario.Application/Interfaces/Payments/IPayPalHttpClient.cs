using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Infrastructure.Paypal
{
    public interface IPayPalHttpClient
    {
        Task<OperationResult<string>> GetAccessTokenAsync(string clientId, string clientSecret);

        // Sobrecarga principal (la más completa)
        Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object? content = null,
            string? rawJsonBody = null,
            Func<int, string, string>? describeError = null);

        // Sobrecarga para content + mensaje de error personalizado
        Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object content,
            Func<int, string, string>? describeError = null);

        // Sobrecarga para rawJsonBody + mensaje de error personalizado
        Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            string rawJsonBody,
            Func<int, string, string>? describeError = null);
    }
}
