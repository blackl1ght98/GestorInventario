using System.Net.Http.Headers;
using System.Text;
using GestorInventario.Application.Interfaces.Payments;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Infrastructure.ExternalServices.Response;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.Paypal
{
    public class PayPalHttpClient : IPayPalHttpClient
    {
        private readonly HttpClient _httpClient;
        private readonly EnvironmentConfig _environmentConfig;
        private readonly ILogger<PayPalHttpClient> _logger;
        private readonly PayPalTokenCache _tokenCache;

        public PayPalHttpClient(
            HttpClient httpClientFactory,
            IConfiguration configuration,
            ILogger<PayPalHttpClient> logger,
            PayPalTokenCache tokenCache)
        {
            _httpClient = httpClientFactory;
            _environmentConfig = new EnvironmentConfig(configuration);
            _logger = logger;
            _tokenCache = tokenCache;
        }

        public async Task<OperationResult<string>> GetAccessTokenAsync(string clientId, string clientSecret)
        {
            try
            {
                var tokenUrl = "v1/oauth2/token";
                var byteArray = Encoding.ASCII.GetBytes($"{clientId}:{clientSecret}");
                var authHeader = Convert.ToBase64String(byteArray);
                var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl);
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authHeader);
                request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    { "grant_type", "client_credentials" }
                });

                var response = await _httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                    return OperationResult<string>.Fail(
                        $"Error al obtener el token de PayPal: {(int)response.StatusCode} - {responseString}");

                var responseJson = JsonConvert.DeserializeObject<TokenResponsePayPal>(responseString);

                if (responseJson?.AccessToken is null)
                    return OperationResult<string>.Fail("No se pudo obtener el token de acceso.");

                // PayPal indica la validez del token (expires_in): se cachea para no
                // repetir el round-trip de autenticación en cada petición.
                if (responseJson.ExpiresIn is > 0)
                    _tokenCache.Set(clientId, responseJson.AccessToken, responseJson.ExpiresIn.Value);

                return OperationResult<string>.Ok(responseJson.AccessToken, "Token de PayPal obtenido");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo inesperado al obtener el token de PayPal");
                return OperationResult<string>.Fail($"Error al obtener el token de PayPal: {ex.Message}");
            }
        }

        private OperationResult<(string ClientId, string ClientSecret)> ObtenerCredenciales()
        {
            var clientId = _environmentConfig.ClientId;
            var clientSecret = _environmentConfig.ClientSecret;

            return string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)
                ? OperationResult<(string, string)>.Fail(
                    "No se puede obtener el cliente id o secreto de cliente")
                : OperationResult<(string, string)>.Ok((clientId, clientSecret));
        }

        public async Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object? content = null,
            string? rawJsonBody = null,
            Func<int, string, string>? describeError = null)
        {
            try
            {
                var credenciales = ObtenerCredenciales();
                if (!credenciales.Success)
                    return OperationResult<T>.Fail(credenciales.Message);

                // Token en caché si sigue vigente; si no, se pide uno nuevo (y se cachea).
                string? bearerToken = _tokenCache.TryGet(credenciales.Data!.ClientId);
                if (bearerToken is null)
                {
                    var token = await GetAccessTokenAsync(credenciales.Data!.ClientId, credenciales.Data.ClientSecret);
                    if (!token.Success)
                        return OperationResult<T>.Fail(token.Message);
                    bearerToken = token.Data;
                }

                var request = new HttpRequestMessage(method, endpoint)
                {
                    Headers = { Authorization = new AuthenticationHeaderValue("Bearer", bearerToken) }
                };

                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                if (rawJsonBody != null)
                {
                    request.Content = new StringContent(rawJsonBody, Encoding.UTF8, "application/json");
                }
                else if (content != null)
                {
                    var json = JsonConvert.SerializeObject(content);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                var response = await _httpClient.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                    return OperationResult<T>.Fail(
                        describeError?.Invoke((int)response.StatusCode, body)
                        ?? $"PayPal error {(int)response.StatusCode}: {body}");

                if (typeof(T) == typeof(string))
                    return OperationResult<T>.Ok((T)(object)body);

                var result = JsonConvert.DeserializeObject<T>(body);

                return result is null
                    ? OperationResult<T>.Fail("Respuesta deserializada es null")
                    : OperationResult<T>.Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en petición PayPal {Method} {Endpoint}", method, endpoint);
                return OperationResult<T>.Fail($"Error inesperado: {ex.Message}");
            }
        }

        // 1. Para POST/PATCH con objeto (el más común para creación/actualización)
        public async Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object content,
            Func<int, string, string>? describeError = null) =>
            await ExecutePayPalRequestAsync<T>(method, endpoint, content, null, describeError);

        // 2. Para POST/PATCH con body JSON crudo
        public async Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            string rawJsonBody,
            Func<int, string, string>? describeError = null) =>
            await ExecutePayPalRequestAsync<T>(method, endpoint, null, rawJsonBody, describeError);
    }
}