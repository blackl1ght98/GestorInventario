using GestorInventario.Infrastructure.Configuration;
using GestorInventario.PruebasUnitarias.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Configuration;

[Collection(EnvironmentVariablesCollection.Name)]
public class AuthenticationConfigurationExtensionsTests
{
    private static IConfiguration Configurar(string mode)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AuthMode"] = mode })
            .Build();

    private static CookieAuthenticationOptions ObtenerOpciones(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    [Theory]
    [InlineData("Symmetric")]
    [InlineData("AsymmetricFixed")]
    public void AddConfigureAuthentication_ModosSinAccessDenied_ConfiguraCookiesBase(string mode)
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", mode));
        var services = new ServiceCollection();

        var resultado = services.AddConfigureAuthentication(Configurar(mode));

        Assert.Same(services, resultado);
        var opciones = ObtenerOpciones(services);
        Assert.True(opciones.Cookie.HttpOnly);
        Assert.True(opciones.Cookie.IsEssential);
        Assert.Equal(SameSiteMode.Lax, opciones.Cookie.SameSite);
        Assert.Equal(CookieSecurePolicy.Always, opciones.Cookie.SecurePolicy);
        Assert.Equal(TimeSpan.FromMinutes(60), opciones.ExpireTimeSpan);
        Assert.True(opciones.SlidingExpiration);
        Assert.Equal("/Auth/Login", opciones.LoginPath.ToString());
        Assert.Equal("/Auth/Logout", opciones.LogoutPath.ToString());
        Assert.Equal("/Account/AccessDenied", opciones.AccessDeniedPath.ToString());
    }

    [Fact]
    public void AddConfigureAuthentication_AsymmetricDynamic_HabilitaAccessDeniedPath()
    {
        const string mode = "AsymmetricDynamic";
        using var env = new EnvironmentVariableScope(("AUTH_MODE", mode));
        var services = new ServiceCollection();

        services.AddConfigureAuthentication(Configurar(mode));

        Assert.Equal("/Auth/AccessDenied",
            ObtenerOpciones(services).AccessDeniedPath.ToString());
    }

    [Fact]
    public void AddConfigureAuthentication_ModoInvalido_LanzaInvalidOperationException()
    {
        const string mode = "ModoRaro";
        using var env = new EnvironmentVariableScope(("AUTH_MODE", mode));
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(
            () => services.AddConfigureAuthentication(Configurar(mode)));

        Assert.Contains("Modo de autenticación no soportado", ex.Message);
        Assert.Contains("Symmetric, AsymmetricFixed, AsymmetricDynamic", ex.Message);
    }

    [Fact]
    public void AddConfigureAuthentication_VariableDeEntorno_PrevaleceSobreConfiguracion()
    {
        using var env = new EnvironmentVariableScope(("AUTH_MODE", "AsymmetricDynamic"));
        var services = new ServiceCollection();

        services.AddConfigureAuthentication(Configurar("Symmetric"));

        Assert.Equal("/Auth/AccessDenied",
            ObtenerOpciones(services).AccessDeniedPath.ToString());
    }
}
