using System.Text.Json;
using System.Text.RegularExpressions;
using GestorInventario.Shared.Security;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Shared;

public class PasswordPolicyTests
{
    private const string ContrasenaValida = "Segura#2026Ab";

    [Fact]
    public void Validate_ContrasenaFuerte_DevuelveNull()
    {
        Assert.Null(PasswordPolicy.Validate(ContrasenaValida));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_VaciaOBlanca_ExigeContrasena(string? password)
    {
        Assert.Equal("La contraseña es requerida.", PasswordPolicy.Validate(password));
    }

    [Fact]
    public void Validate_MenorQueElMinimo_Falla()
    {
        var password = "Ab1!" + new string('x', PasswordPolicy.MinLength - 5);

        Assert.Equal(
            $"La contraseña debe tener entre {PasswordPolicy.MinLength} y {PasswordPolicy.MaxLength} caracteres.",
            PasswordPolicy.Validate(password));
    }

    [Fact]
    public void Validate_MayorQueElMaximo_Falla()
    {
        var password = "Ab1!" + new string('x', PasswordPolicy.MaxLength);

        Assert.Equal(
            $"La contraseña debe tener entre {PasswordPolicy.MinLength} y {PasswordPolicy.MaxLength} caracteres.",
            PasswordPolicy.Validate(password));
    }

    [Fact]
    public void Validate_JustoEnLosLimites_EsValida()
    {
        var enElMinimo = "Ab1!" + new string('x', PasswordPolicy.MinLength - 4);
        var enElMaximo = "Ab1!" + new string('x', PasswordPolicy.MaxLength - 4);

        Assert.Null(PasswordPolicy.Validate(enElMinimo));
        Assert.Null(PasswordPolicy.Validate(enElMaximo));
    }

    [Theory]
    [InlineData("minusculas1!", "mayúscula")]
    [InlineData("MAYUSCULAS1!", "minúscula")]
    [InlineData("SinNumeros!", "número")]
    [InlineData("SinEspecial1", "especial")]
    public void Validate_ClaseDeCaracterAusente_DevuelveLaReglaCorrespondiente(
        string password, string fragmentoEsperado)
    {
        var mensaje = PasswordPolicy.Validate(password);

        Assert.NotNull(mensaje);
        Assert.Contains(fragmentoEsperado, mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ClientRequirements_EsSubconjuntoDeLasReglasDelServidor()
    {
        Assert.NotEmpty(PasswordPolicy.ClientRequirements);

        foreach (var reglaCliente in PasswordPolicy.ClientRequirements)
        {
            Assert.Contains(
                PasswordPolicy.Requirements,
                reglaServidor => reglaServidor.Key == reglaCliente.Key
                                 && reglaServidor.ClientPattern == reglaCliente.ClientPattern);
        }
    }

    [Fact]
    public void ToClientJson_ExponeLimitesYPatrones()
    {
        using var json = JsonDocument.Parse(PasswordPolicy.ToClientJson());
        var root = json.RootElement;

        Assert.Equal(PasswordPolicy.MinLength, root.GetProperty("minLength").GetInt32());
        Assert.Equal(PasswordPolicy.MaxLength, root.GetProperty("maxLength").GetInt32());

        var reglas = root.GetProperty("rules").EnumerateArray().ToArray();
        var reglasConPatron = PasswordPolicy.ClientRequirements
            .Where(regla => regla.ClientPattern is not null)
            .ToArray();
        Assert.Equal(reglasConPatron.Length, reglas.Length);

        foreach (var regla in reglas)
        {
            var patron = regla.GetProperty("pattern").GetString();

            Assert.False(string.IsNullOrWhiteSpace(patron));
            Assert.False(string.IsNullOrWhiteSpace(regla.GetProperty("description").GetString()));
        }
    }

    [Fact]
    public void PatronesDelCliente_CoincidenConLaValidacionDelServidor()
    {
        var incumplidas = new[]
        {
            "minusculas1!",
            "MAYUSCULAS1!",
            "SinNumeros!",
            "SinEspecial1"
        };

        foreach (var password in incumplidas)
        {
            var reglasQueFallan = PasswordPolicy.ClientRequirements
                .Where(regla => regla.ClientPattern is not null)
                .Where(regla => !Regex.IsMatch(password, regla.ClientPattern!))
                .ToArray();

            Assert.NotEmpty(reglasQueFallan);
        }

        foreach (var regla in PasswordPolicy.ClientRequirements.Where(regla => regla.ClientPattern is not null))
        {
            Assert.True(
                Regex.IsMatch(ContrasenaValida, regla.ClientPattern!),
                $"La contraseña valida no cumple la regla '{regla.Key}' en el patrón del cliente.");
        }
    }
}
