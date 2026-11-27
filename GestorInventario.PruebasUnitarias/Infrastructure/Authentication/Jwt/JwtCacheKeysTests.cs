using GestorInventario.Infrastructure.Authentication.Jwt;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

public class JwtCacheKeysTests
{
    [Fact]
    public void Build_UserIdNumerico_DevuelveClavesHistoricas()
    {
        Assert.Equal("42PublicKey", JwtCacheKeys.Build(42, TokenPurpose.Access));
        Assert.Equal("42PublicKeyRefresco", JwtCacheKeys.Build(42, TokenPurpose.Refresh));
    }

    [Fact]
    public void Build_UserIdTexto_DevuelveMismaClaveQueVersionNumerica()
    {
        Assert.Equal(JwtCacheKeys.Build(42, TokenPurpose.Access), JwtCacheKeys.Build("42", TokenPurpose.Access));
        Assert.Equal(JwtCacheKeys.Build("kid-1", TokenPurpose.Refresh), "kid-1PublicKeyRefresco");
    }

    [Fact]
    public void Build_PropositoNoSoportado_LanzaArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JwtCacheKeys.Build(1, (TokenPurpose)99));
    }

    [Fact]
    public void TtlFor_Access_SinExpiracion()
    {
        Assert.Null(JwtCacheKeys.TtlFor(TokenPurpose.Access));
    }

    [Fact]
    public void TtlFor_Refresh_30Dias()
    {
        Assert.Equal(TimeSpan.FromDays(30), JwtCacheKeys.TtlFor(TokenPurpose.Refresh));
    }

    [Fact]
    public void TtlFor_PropositoNoSoportado_LanzaArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JwtCacheKeys.TtlFor((TokenPurpose)99));
    }
}
