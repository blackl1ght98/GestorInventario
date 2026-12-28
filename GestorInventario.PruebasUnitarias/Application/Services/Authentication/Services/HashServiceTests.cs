using GestorInventario.Infrastructure.Authentication.Hash;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Authentication.Services;

/// <summary>
/// HashService no depende de nada externo: solo PBKDF2, por eso no se usan mocks.
/// </summary>
public class HashServiceTests
{
    private readonly HashService _sut = new();

    private static readonly byte[] SaltFijo =
        { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

    [Fact]
    public void Hash_MismaPassword_DosVeces_ProduceSaltsDiferentes()
    {
        var resultado1 = _sut.Hash("MiPassword123!");
        var resultado2 = _sut.Hash("MiPassword123!");

        Assert.NotEqual(resultado1.Salt, resultado2.Salt);
        Assert.NotEqual(resultado1.Hash, resultado2.Hash);
    }

    [Fact]
    public void Hash_MismaPassword_MismoSalt_ProduceMismoHash()
    {
        var resultado1 = _sut.Hash("PasswordFijo", SaltFijo);
        var resultado2 = _sut.Hash("PasswordFijo", SaltFijo);

        Assert.Equal(resultado1.Hash, resultado2.Hash);
        Assert.Equal(resultado1.Salt, resultado2.Salt);
    }

    [Fact]
    public void Hash_DiferentePassword_MismoSalt_ProduceHashDiferente()
    {
        var resultado1 = _sut.Hash("PasswordA", SaltFijo);
        var resultado2 = _sut.Hash("PasswordB", SaltFijo);

        Assert.NotEqual(resultado1.Hash, resultado2.Hash);
    }

    [Fact]
    public void Hash_Resultado_HashEsBase64De32Bytes()
    {
        var resultado = _sut.Hash("CualquierPassword");

        Assert.NotNull(resultado.Hash);
        Assert.NotEmpty(resultado.Hash);
        Assert.Equal(44, resultado.Hash.Length);
        Assert.DoesNotContain(" ", resultado.Hash);
        Assert.Equal(32, Convert.FromBase64String(resultado.Hash).Length);
    }

    [Fact]
    public void Hash_Resultado_SaltTiene16Bytes()
    {
        var resultado = _sut.Hash("CualquierPassword");

        Assert.NotNull(resultado.Salt);
        Assert.Equal(16, resultado.Salt.Length);
    }
}
