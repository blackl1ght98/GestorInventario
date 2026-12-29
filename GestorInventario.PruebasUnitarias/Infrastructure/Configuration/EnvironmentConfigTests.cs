using GestorInventario.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Configuration;

public class EnvironmentConfigTests
{
    private static IConfiguration CrearConfig(string clave, string valor) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [clave] = valor })
            .Build();

    [Fact]
    public void GetOrThrow_ValorConCRFinal_LoRecortaSinTocarElInterior()
    {
        // Caso real: .env con CRLF → el valor llega con \r final.
        var config = CrearConfig("Email:Host", " smtp.test \r");
        var sut = new EnvironmentConfig(config);

        Assert.Equal("smtp.test", sut.EmailHost);
    }

    [Fact]
    public void GetOrThrow_AppPasswordConEspaciosInternos_SeConservaIntacta()
    {
        // La app password de Google viene como "xxxx xxxx xxxx xxxx":
        // el Trim de bordes NO debe tocar los espacios internos.
        var config = CrearConfig("Email:PassWord", "abcd efgh ijkl mnop\r");
        var sut = new EnvironmentConfig(config);

        Assert.Equal("abcd efgh ijkl mnop", sut.EmailPassword);
    }

    [Fact]
    public void GetOrThrow_ValorSoloBlancos_LanzaConfigError()
    {
        var config = CrearConfig("Email:Host", "   \r  ");
        var sut = new EnvironmentConfig(config);

        var ex = Assert.Throws<InvalidOperationException>(() => sut.EmailHost);
        Assert.Contains("Falta la variable obligatoria", ex.Message);
    }

    [Fact]
    public void GetInt_SinValor_DevuelveDefaultsDeBloqueo()
    {
        var config = new ConfigurationBuilder().Build();
        var sut = new EnvironmentConfig(config);

        Assert.Equal(5, sut.LoginMaxFallos);
        Assert.Equal(15, sut.LoginVentanaMinutos);
        Assert.Equal(15, sut.LoginBloqueoMinutos);
    }

    [Fact]
    public void GetInt_ConValor_Positivo_LoDevuelve()
    {
        var config = CrearConfig("Login:MaxFallos", "8");
        var sut = new EnvironmentConfig(config);

        Assert.Equal(8, sut.LoginMaxFallos);
    }

    [Fact]
    public void GetInt_ConValorNoPositivo_LanzaInvalidOperationException()
    {
        var config = CrearConfig("Login:MaxFallos", "0");
        var sut = new EnvironmentConfig(config);

        var ex = Assert.Throws<InvalidOperationException>(() => sut.LoginMaxFallos);
        Assert.Contains("entero positivo", ex.Message);
    }
}
