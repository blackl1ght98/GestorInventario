using Newtonsoft.Json;

namespace GestorInventario.Infrastructure.ExternalServices.Response
{
    public record TokenResponsePayPal
    {
        [JsonProperty("access_token")]
        public required string AccessToken { get; init; }

        [JsonProperty("expires_in")]
        public int? ExpiresIn { get; init; } // Segundos de validez del token (los envía PayPal)
    }
}
