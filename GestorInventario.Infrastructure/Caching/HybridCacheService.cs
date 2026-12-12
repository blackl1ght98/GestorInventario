using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace GestorInventario.Infrastructure.Caching
{
    public class HybridCacheService : IHybridCacheService
    {
        private readonly IDistributedCache _distributedCache;
        private readonly IMemoryCache _memoryCache;
        private readonly IConnectionMultiplexer? _redis;
        private readonly object _sync = new();

        public HybridCacheService(IDistributedCache distributedCache, IMemoryCache memoryCache, IConnectionMultiplexer? redis)
        {
            _distributedCache = distributedCache;
            _memoryCache = memoryCache;
            _redis = redis;
        }

        // Sin Redis configurado se usa memoria (desarrollo / una sola instancia).
        // Con Redis configurado pero caído, fallamos cerrado: un fallback distinto
        // por nodo rompería la coherencia entre instancias.
        private bool UseRedis()
        {
            if (_redis is null)
                return false;

            if (_redis.IsConnected)
                return true;

            throw new RedisRequeridoException();
        }

        public async Task SetStringAsync(string key, string value, TimeSpan? expiry = null)
        {
            if (UseRedis())
                await _distributedCache.SetStringAsync(key, value, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromDays(30) });
            else
                _memoryCache.Set(key, value, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromDays(30)
                });
        }

        public async Task<string?> GetStringAsync(string key)
        {
            if (UseRedis())
                return await _distributedCache.GetStringAsync(key);

            _memoryCache.TryGetValue(key, out string? value);
            return value;
        }
        public async Task RemoveAsync(string key)
        {
            if (UseRedis())
            {
                await _distributedCache.RemoveAsync(key);
            }
            else
            {
                lock (_sync)
                {
                    _memoryCache.Remove(key);
                }
                await Task.CompletedTask;
            }
        }

        

        
    }
}
