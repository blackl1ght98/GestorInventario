using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;


namespace GestorInventario.Infrastructure.Extensions
{
    public static class RedisServiceCollectionExtensions
    {
        public static IServiceCollection ConfigureRedis(
            this IServiceCollection services,
            string connectionString)
        {
            // Redis está activo por configuración: si no conecta, fallamos en el arranque.
            // Caer silenciosamente a memoria deja cada instancia con su propio estado
            // (jti, códigos MFA) y rompe la coherencia en multi-instancia.
            try
            {
                var multiplexer = ConnectionMultiplexer.Connect(connectionString);

                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = connectionString;
                    options.InstanceName = "GestorInventario";
                });

                services.AddSingleton<IConnectionMultiplexer>(multiplexer);
                return services;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Redis está configurado (USE_REDIS=true) pero no se pudo conectar. " +
                    "Configure Redis o desactive USE_REDIS para usar la caché en memoria.",
                    ex);
            }
        }

        
    }
}