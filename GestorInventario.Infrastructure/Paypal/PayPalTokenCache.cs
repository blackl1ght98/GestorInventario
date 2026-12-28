using System.Collections.Concurrent;

namespace GestorInventario.Infrastructure.Paypal
{
    /// <summary>
    /// Caché singleton de tokens de acceso de PayPal.
    /// PayPal emite el mismo token durante su ventana de validez (expires_in),
    /// pero pedirlo en cada petición añade un round-trip extra a cada llamada.
    /// Esta caché evita ese round-trip mientras el token siga vigente.
    /// </summary>
    public sealed class PayPalTokenCache
    {
        // Margen para renovar el token antes de que caduque exactamente.
        private const int MargenSeguridadSegundos = 60;

        private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Expiry)> _cache = new();

        /// <summary>Devuelve el token vigente para el clientId indicado, o null si no hay o está caducado.</summary>
        public string? TryGet(string clientId)
        {
            if (_cache.TryGetValue(clientId, out var entrada) && DateTimeOffset.UtcNow < entrada.Expiry)
                return entrada.Token;

            return null;
        }

        /// <summary>
        /// Guarda el token con su expiración calculada a partir de expires_in (segundos).
        /// Si el plazo es demasiado corto para el margen de seguridad, no se cachea.
        /// </summary>
        public void Set(string clientId, string token, int expiresInSegundos)
        {
            if (string.IsNullOrWhiteSpace(token) || expiresInSegundos <= MargenSeguridadSegundos)
                return;

            _cache[clientId] = (
                token,
                DateTimeOffset.UtcNow.AddSeconds(expiresInSegundos - MargenSeguridadSegundos));
        }
    }
}
