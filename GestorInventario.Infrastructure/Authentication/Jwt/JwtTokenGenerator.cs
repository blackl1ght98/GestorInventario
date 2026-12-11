using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Domain.enums.Auth;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public class JwtTokenGenerator:IJwtTokenGenerator
{
    private readonly IJwtTokenSettings _jwtTokenSettings;
    private readonly ISigningCredentialsProvider _credentialsProvider;
    private readonly IRefreshTokenStore _refreshTokenStore;

    public JwtTokenGenerator(
        IJwtTokenSettings jwtTokenSettings,
        ISigningCredentialsProvider credentialsProvider,
        IRefreshTokenStore refreshTokenStore)
    {
        _jwtTokenSettings = jwtTokenSettings;
        _credentialsProvider = credentialsProvider;
        _refreshTokenStore = refreshTokenStore;
    }

    public async Task<string> GenerateAccessTokenAsync(TokenUserClaimsDto usuario)
    {
        var credentials = await _credentialsProvider.GetCredentialsAsync(usuario, TokenPurpose.Access);
        var minutos = _jwtTokenSettings.ObtenerDuracionAccessTokenMinutos();
        return WriteToken(usuario, credentials, DateTime.UtcNow.AddMinutes(minutos), TokenPurpose.Access);
    }

    public async Task<string> GenerateRefreshTokenAsync(TokenUserClaimsDto usuario)
    {
        var credentials = await _credentialsProvider.GetCredentialsAsync(usuario, TokenPurpose.Refresh);

        var horas = _jwtTokenSettings.ObtenerDuracionRefreshTokenHoras();
        var jti = Guid.NewGuid().ToString("N");
        var token = WriteToken(
            usuario, credentials, DateTime.UtcNow.AddHours(horas), TokenPurpose.Refresh, jti);

        // El jti debe sobrevivir al ClockSkew: ValidateLifetime acepta el refresh
        // durante esos minutos después de exp, y el store no debe verlo como reuso.
        await _refreshTokenStore.RegisterAsync(
            usuario.usuarioId, jti, TimeSpan.FromHours(horas) + JwtTokenConstants.ClockSkew);
        return token;
    }

    private string WriteToken(
        TokenUserClaimsDto usuario,
        SigningCredentials credentials,
        DateTime expiresAt,
        TokenPurpose purpose,
        string? jti = null)
    {
        var claims = _jwtTokenSettings.CrearClaims(usuario).ToList();
        claims.Add(new Claim(JwtTokenConstants.PurposeClaim,
            purpose == TokenPurpose.Refresh
                ? JwtTokenConstants.RefreshPurpose
                : JwtTokenConstants.AccessPurpose));
        if (jti is not null)
            claims.Add(new Claim(JwtRegisteredClaimNames.Jti, jti));

        var token = new JwtSecurityToken(
            issuer: _jwtTokenSettings.ObtenerIssuer(),
            audience: _jwtTokenSettings.ObtenerAudience(),
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}