using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Caching
{
    public interface IHybridCacheService
    {
        Task SetStringAsync(string key, string value, TimeSpan? expiry = null);
        Task<string?> GetStringAsync(string key);
        void SetLocal(string key, string value);
        string? GetLocal(string key);
        Task RemoveAsync(string key);

        /// <summary>
        /// Consume de forma atómica el valor de <paramref name="key"/>: lo devuelve y lo elimina
        /// en una sola operación, evitando carreras de condiciones entre lecturas concurrentes.
        /// </summary>
        /// <param name="key">Clave a consumir.</param>
        /// <returns>Ok con el valor si existía; Fail si no existía.</returns>
        Task<OperationResult<string>> TryConsumeAsync(string key);
    }
}
