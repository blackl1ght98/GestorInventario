using System.IdentityModel.Tokens.Jwt;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Infrastructure.Interfaces;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.Jwt;

public class JwtTokenGenerator:IJwtTokenGenerator
{
    private readonly IJwtTokenSettings _jwtTokenSettings;
    private readonly ISigningCredentialsProvider _credentialsProvider;

    public JwtTokenGenerator(
        IJwtTokenSettings jwtTokenSettings,
        ISigningCredentialsProvider credentialsProvider)
    {
        _jwtTokenSettings = jwtTokenSettings;
        _credentialsProvider = credentialsProvider;
    }

    public async Task<string> GenerateAccessTokenAsync(TokenUserClaimsDto usuario)
    {
        var credentials = await _credentialsProvider.GetCredentialsAsync(
            usuario,
            cacheKeySuffix: "PublicKey");

        var minutos = _jwtTokenSettings.ObtenerDuracionAccessTokenMinutos();
        return WriteToken(usuario, credentials, DateTime.UtcNow.AddMinutes(minutos));
    }

    public async Task<string> GenerateRefreshTokenAsync(TokenUserClaimsDto usuario)
    {
        var credentials = await _credentialsProvider.GetCredentialsAsync(
            usuario,
            cacheKeySuffix: "PublicKeyRefresco",
            cacheTtl: TimeSpan.FromDays(30));

        var horas = _jwtTokenSettings.ObtenerDuracionRefreshTokenHoras();
        return WriteToken(usuario, credentials, DateTime.UtcNow.AddHours(horas));
    }

    private string WriteToken(
        TokenUserClaimsDto usuario,
        SigningCredentials credentials,
        DateTime expiresAt)
    {
        var token = new JwtSecurityToken(
            issuer: _jwtTokenSettings.ObtenerIssuer(),
            audience: _jwtTokenSettings.ObtenerAudience(),
            claims: _jwtTokenSettings.CrearClaims(usuario),
            expires: expiresAt,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}