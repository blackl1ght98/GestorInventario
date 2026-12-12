using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

public class RefreshTokenStoreTests
{
    private const string Jti = "0123456789abcdef0123456789abcdef";
    private const string OtroJti = "fedcba9876543210fedcba9876543210";
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(24);

    [Fact]
    public async Task Consumir_RegistradoUnaSolaVez_ConsumeYRechazaElReuso()
    {
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis: null);
        await sut.RegisterAsync(7, Jti, Ttl);

        Assert.Equal(RefreshTokenConsumption.Consumed, await sut.ConsumeAsync(7, Jti));
        Assert.Equal(RefreshTokenConsumption.ConcurrentRenewal, await sut.ConsumeAsync(7, Jti));
    }

    [Fact]
    public async Task Consumir_TrasRevocarTodo_DetectaReusoReal()
    {
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis: null);
        await sut.RegisterAsync(7, Jti, Ttl);

        await sut.RevokeAllAsync(7);

        Assert.Equal(RefreshTokenConsumption.ReusedOrExpired, await sut.ConsumeAsync(7, Jti));
    }

    [Fact]
    public async Task Consumir_NoRegistrado_Rechaza()
    {
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis: null);

        Assert.Equal(RefreshTokenConsumption.ReusedOrExpired, await sut.ConsumeAsync(7, Jti));
    }

    [Fact]
    public async Task RevocarTodos_InvalidaTodosLosRefreshDelUsuario()
    {
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis: null);
        await sut.RegisterAsync(7, Jti, Ttl);
        await sut.RegisterAsync(7, OtroJti, Ttl);

        await sut.RevokeAllAsync(7);

        Assert.Equal(RefreshTokenConsumption.ReusedOrExpired, await sut.ConsumeAsync(7, Jti));
        Assert.Equal(RefreshTokenConsumption.ReusedOrExpired, await sut.ConsumeAsync(7, OtroJti));
    }

    [Fact]
    public async Task RegistrarConRedis_EscribeTokenConTtlYLoAñadeAlIndice()
    {
        var (sut, db) = CrearSutConRedis();

        await sut.RegisterAsync(7, Jti, Ttl);

        var escritura = Assert.Single(db.Invocations.Where(i =>
            i.Method.Name == "StringSetAsync" &&
            i.Arguments[0].ToString() == $"{JwtTokenConstants.RefreshTokenKeyPrefix}7:{Jti}"));
        Assert.Equal($"{JwtTokenConstants.RefreshTokenKeyPrefix}7:{Jti}", escritura.Arguments[0].ToString());
        Assert.Equal("1", escritura.Arguments[1].ToString());
        Assert.Contains("86400", escritura.Arguments[2].ToString()!); // 24 h en segundos

        var indice = Assert.Single(db.Invocations.Where(i => i.Method.Name == "SetAddAsync"));
        Assert.Equal($"{JwtTokenConstants.RefreshIndexKeyPrefix}7", indice.Arguments[0].ToString());
        Assert.Equal(Jti, indice.Arguments[1].ToString());
    }

    [Fact]
    public async Task ConsumirConRedis_BorraLaClaveAtomicamente()
    {
        var (sut, db) = CrearSutConRedis();
        db.Setup(d => d.KeyDeleteAsync(
                It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        var resultado = await sut.ConsumeAsync(7, Jti);

        Assert.Equal(RefreshTokenConsumption.Consumed, resultado);
        db.Verify(d => d.KeyDeleteAsync(
            $"{JwtTokenConstants.RefreshTokenKeyPrefix}7:{Jti}", It.IsAny<CommandFlags>()), Times.Once);
    }

    [Fact]
    public async Task ConsumirConRedis_ClaveYaBorrada_DetectaReuso()
    {
        var (sut, db) = CrearSutConRedis();
        db.Setup(d => d.KeyDeleteAsync(
                It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(false);

        Assert.Equal(RefreshTokenConsumption.ReusedOrExpired, await sut.ConsumeAsync(7, Jti));
    }

    [Fact]
    public async Task Consumir_DespuesDelTtl_NoPuedeUsarElJti()
    {
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis: null);

        await sut.RegisterAsync(7, Jti, TimeSpan.FromMilliseconds(1));
        await Task.Delay(100);

        // El token ha caducado: aunque siga en la ventana de rotación, no se consume.
        Assert.NotEqual(RefreshTokenConsumption.Consumed, await sut.ConsumeAsync(7, Jti));
    }

    [Fact]
    public async Task RedisConfiguradoPeroCaido_FallaCerradoEnVezDeUsarMemoriaLocal()
    {
        var redis = new Mock<IConnectionMultiplexer>();
        redis.Setup(r => r.IsConnected).Returns(false);
        var sut = new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis.Object);

        await Assert.ThrowsAsync<RedisRequeridoException>(() => sut.RegisterAsync(7, Jti, Ttl));
        await Assert.ThrowsAsync<RedisRequeridoException>(() => sut.ConsumeAsync(7, Jti));
        await Assert.ThrowsAsync<RedisRequeridoException>(() => sut.RevokeAllAsync(7));
    }

    private static (RefreshTokenStore Store, Mock<IDatabase> Database) CrearSutConRedis()
    {
        var db = new Mock<IDatabase>();
        var redis = new Mock<IConnectionMultiplexer>();
        redis.Setup(r => r.IsConnected).Returns(true);
        redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(db.Object);

        return (new RefreshTokenStore(new MemoryCache(new MemoryCacheOptions()), redis.Object), db);
    }
}
