using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Caching
{
    public interface IHybridCacheService
    {
        Task SetStringAsync(string key, string value, TimeSpan? expiry = null);
        Task<string?> GetStringAsync(string key);
     
        Task RemoveAsync(string key);

        
    }
}
