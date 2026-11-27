using GestorInventario.Infrastructure.Authentication.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestorInventario.Infrastructure.Configuration
{
    public static class AuthenticationConfigurationExtensions
    {
        public static IServiceCollection AddConfigureAuthentication(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            var mode = new EnvironmentConfig(configuration).AuthMode;

            if (mode is not ("Symmetric" or "AsymmetricFixed" or "AsymmetricDynamic"))
            {
                throw new InvalidOperationException(
                    $"Modo de autenticación no soportado: {mode}. " +
                    "Valores válidos: Symmetric, AsymmetricFixed, AsymmetricDynamic.");
            }

            services.AddBaseCookieAuth(
                securePolicy: CookieSecurePolicy.Always,
                includeAccessDeniedPath: mode == "AsymmetricDynamic");

            return services;
        }
    }
}