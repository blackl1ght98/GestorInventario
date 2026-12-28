using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Authentication.Jwt;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Authentication.Jwt;

public class JwtCacheKeysTests
{
    private const string Kid = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void Build_Kid_DevuelveClavesConPrefijo()
    {
        Assert.Equal(
            $"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.AccessPublicKeySuffix}",
            JwtCacheKeys.Build(Kid, TokenPurpose.Access));
        Assert.Equal(
            $"{JwtTokenConstants.CacheKeyPrefix}{Kid}{JwtTokenConstants.RefreshPublicKeySuffix}",
            JwtCacheKeys.Build(Kid, TokenPurpose.Refresh));
    }

    [Fact]
    public void Build_KidsDistintos_DevuelveClavesDistintas()
    {
        var otroKid = "fedcba9876543210fedcba9876543210";

        Assert.NotEqual(
            JwtCacheKeys.Build(Kid, TokenPurpose.Access),
            JwtCacheKeys.Build(otroKid, TokenPurpose.Access));
    }

    [Fact]
    public void Build_PropositoNoSoportado_LanzaArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JwtCacheKeys.Build(Kid, (TokenPurpose)99));
    }

    [Fact]
    public void TtlFor_Access_DuracionDelTokenMasMargenDeRenovacion()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), JwtCacheKeys.TtlFor(TokenPurpose.Access, 10, 24));
    }

    [Fact]
    public void TtlFor_Refresh_DuracionDelTokenMasMargenDeRenovacion()
    {
        Assert.Equal(TimeSpan.FromHours(30), JwtCacheKeys.TtlFor(TokenPurpose.Refresh, 10, 24));
    }

    [Fact]
    public void TtlFor_DuracionesPersonalizadas_SeReflejanEnElTtl()
    {
        Assert.Equal(TimeSpan.FromMinutes(25), JwtCacheKeys.TtlFor(TokenPurpose.Access, 20, 24));
        Assert.Equal(TimeSpan.FromHours(54), JwtCacheKeys.TtlFor(TokenPurpose.Refresh, 10, 48));
    }

    [Fact]
    public void TtlFor_PropositoNoSoportado_LanzaArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JwtCacheKeys.TtlFor((TokenPurpose)99, 10, 24));
    }
}
