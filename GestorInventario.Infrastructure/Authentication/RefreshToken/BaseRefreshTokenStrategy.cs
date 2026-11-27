using System.IdentityModel.Tokens.Jwt;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.RefreshToken
{
    public abstract class BaseRefreshTokenStrategy: IRefreshTokenStrategy
    {
        protected readonly IJwtTokenSettings _jwtTokenSettings;
       
        protected BaseRefreshTokenStrategy(IJwtTokenSettings jwtTokenSettings)
        {
           
            _jwtTokenSettings = jwtTokenSettings;
            
        }
        protected abstract Task<SigningCredentials> GetSigningCredentialsAsync(TokenUserClaimsDto credencialesUsuario);

        public virtual async Task<string> GenerarTokenRefresco(TokenUserClaimsDto credencialesUsuario)
        {
          

            var credentials = await GetSigningCredentialsAsync(credencialesUsuario);

            var horas = _jwtTokenSettings.ObtenerDuracionRefreshTokenHoras();
            var token = new JwtSecurityToken(
                issuer: _jwtTokenSettings.ObtenerIssuer(),
                audience: _jwtTokenSettings.ObtenerAudience(),
                claims: _jwtTokenSettings.CrearClaims(credencialesUsuario),
                expires: DateTime.UtcNow.AddHours(horas),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
