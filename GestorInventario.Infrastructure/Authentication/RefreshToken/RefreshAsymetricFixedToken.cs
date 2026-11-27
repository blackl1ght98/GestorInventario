
using System.Security.Cryptography;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Authentication.RefreshToken
{
    public class RefreshAsymetricFixedToken : BaseRefreshTokenStrategy
    {
     
        public RefreshAsymetricFixedToken(
            IJwtTokenSettings jwtTokenSettings)
            :base(jwtTokenSettings)
        {
       
        }

        protected override Task<SigningCredentials> GetSigningCredentialsAsync(TokenUserClaimsDto usuario)
        {
            var privateKeyXml = _jwtTokenSettings.ObtenerClavePrivada();

            if (string.IsNullOrEmpty(privateKeyXml))
                throw new InvalidOperationException("La clave privada no está configurada.");

            using var rsa = RSA.Create();
            rsa.FromXmlString(privateKeyXml);

            var credentials = new SigningCredentials(
                new RsaSecurityKey(rsa.ExportParameters(true))
                {
                    KeyId = usuario.usuarioId.ToString()
                },
                SecurityAlgorithms.RsaSha256);

            return Task.FromResult(credentials);
        }
    }
}
