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
            catch
            {
                // Si Redis está activo pero no responde, la aplicación debe arrancar.
                services.AddDistributedMemoryCache();
                return services;
            }
        }

        
    }
}