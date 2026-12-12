using GestorInventario.Infrastructure.Caching;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Domain.enums;
using GestorInventario.Domain.enums.Auth;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

/// <summary>
/// Guarda un jti por refresh token con TTL igual al del token. El consumo usa
/// KeyDelete (atómico en Redis) para que dos peticiones concurrentes no puedan
/// usar el mismo refresh. Si Redis no está configurado se usa MemoryCache; si
/// está configurado pero caído se falla cerrado para no perder coherencia entre
/// instancias (cada nodo tendría su propio jti).
/// </summary>
public sealed class RefreshTokenStore : IRefreshTokenStore
{
    private const string PrefijoTokens = "jwt:refresh:";
    private const string PrefijoIndice = "jwt:refresh:index:";
    private const string PrefijoRotacion = "jwt:refresh:rotated:";
    private static readonly TimeSpan VentanaRotacion = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache _memoria;
    private readonly IConnectionMultiplexer? _redis;
    private readonly object _sync = new();

    public RefreshTokenStore(IMemoryCache memoria, IConnectionMultiplexer? redis)
    {
        _memoria = memoria;
        _redis = redis;
    }

    private bool DebeUsarRedis()
    {
        if (_redis is null)
            return false;

        if (_redis.IsConnected)
            return true;

        throw new RedisRequeridoException();
    }

    private static string ClaveToken(int usuarioId, string jti) => $"{PrefijoTokens}{usuarioId}:{jti}";
    private static string ClaveIndice(int usuarioId) => $"{PrefijoIndice}{usuarioId}";
    private static string ClaveRotacion(int usuarioId) => $"{PrefijoRotacion}{usuarioId}";

    public async Task RegisterAsync(int usuarioId, string jti, TimeSpan ttl)
    {
        if (DebeUsarRedis())
        {
            var db = _redis!.GetDatabase();
            await db.StringSetAsync(ClaveToken(usuarioId, jti), "1", ttl);
            await db.SetAddAsync(ClaveIndice(usuarioId), jti);
            await db.KeyExpireAsync(ClaveIndice(usuarioId), ttl);
            await db.StringSetAsync(ClaveRotacion(usuarioId), "1", VentanaRotacion);
            return;
        }

        lock (_sync)
        {
            _memoria.Set(ClaveToken(usuarioId, jti), true, ttl);
            ObtenerIndiceMemoria(usuarioId, ttl).Add(jti);
            _memoria.Set(ClaveRotacion(usuarioId), true, VentanaRotacion);
        }
    }

    public async Task<RefreshTokenConsumption> ConsumeAsync(int usuarioId, string jti)
    {
        if (DebeUsarRedis())
        {
            var db = _redis!.GetDatabase();
            if (!await db.KeyDeleteAsync(ClaveToken(usuarioId, jti)))
                return await db.KeyExistsAsync(ClaveRotacion(usuarioId))
                    ? RefreshTokenConsumption.ConcurrentRenewal
                    : RefreshTokenConsumption.ReusedOrExpired;

            await db.SetRemoveAsync(ClaveIndice(usuarioId), jti);
            return RefreshTokenConsumption.Consumed;
        }

        lock (_sync)
        {
            var clave = ClaveToken(usuarioId, jti);
            if (!_memoria.TryGetValue(clave, out bool activo) || !activo)
                return _memoria.TryGetValue(ClaveRotacion(usuarioId), out bool rotado) && rotado
                    ? RefreshTokenConsumption.ConcurrentRenewal
                    : RefreshTokenConsumption.ReusedOrExpired;

            _memoria.Remove(clave);
            ObtenerIndiceMemoria(usuarioId, ttl: TimeSpan.FromDays(30)).Remove(jti);
            return RefreshTokenConsumption.Consumed;
        }
    }

    public async Task RevokeAllAsync(int usuarioId)
    {
        if (DebeUsarRedis())
        {
            var db = _redis!.GetDatabase();
            var indice = ClaveIndice(usuarioId);
            var jtis = await db.SetMembersAsync(indice);
            foreach (var jti in jtis)
                await db.KeyDeleteAsync(ClaveToken(usuarioId, jti.ToString()!));

            await db.KeyDeleteAsync(indice);
            await db.KeyDeleteAsync(ClaveRotacion(usuarioId));
            return;
        }

        lock (_sync)
        {
            foreach (var jti in ObtenerIndiceMemoria(usuarioId, ttl: TimeSpan.FromDays(30)))
                _memoria.Remove(ClaveToken(usuarioId, jti));

            _memoria.Remove(ClaveIndice(usuarioId));
            _memoria.Remove(ClaveRotacion(usuarioId));
        }
    }

    private HashSet<string> ObtenerIndiceMemoria(int usuarioId, TimeSpan ttl)
    {
        var clave = ClaveIndice(usuarioId);
        if (!_memoria.TryGetValue(clave, out HashSet<string>? jtis) || jtis is null)
            jtis = new HashSet<string>();

        _memoria.Set(clave, jtis, ttl);
        return jtis;
    }
}
