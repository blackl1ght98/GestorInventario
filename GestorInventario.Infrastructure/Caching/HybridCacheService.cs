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

        private bool UseRedis() => _redis != null && _redis.IsConnected;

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

        public async Task<OperationResult<string>> TryConsumeAsync(string key)
        {
            if (UseRedis())
            {
                var db = _redis!.GetDatabase();
                var value = await db.StringGetAsync(key);
                if (value.HasValue)
                {
                    await db.KeyDeleteAsync(key);
                    return OperationResult<string>.Ok(value.ToString());
                }
                return OperationResult<string>.Fail();
            }

            lock (_sync)
            {
                if (_memoryCache.TryGetValue(key, out string? val) && val is not null)
                {
                    _memoryCache.Remove(key);
                    return OperationResult<string>.Ok(val);
                }
                return OperationResult<string>.Fail();
            }
        }

        // Métodos para cuando sea necesario usar la memoria local
        public void SetLocal(string key, string value) => _memoryCache.Set(key, value);
        public string? GetLocal(string key) { _memoryCache.TryGetValue(key, out string? value); return value; }
    }
}
