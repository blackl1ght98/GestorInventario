using GestorInventario.Domain.enums.Auth;
using Microsoft.IdentityModel.Tokens;

namespace GestorInventario.Infrastructure.Interfaces;

public interface ISigningCredentialsProvider
{
    /// <summary>
    /// Devuelve las credenciales de firma para el propósito indicado. El usuario
    /// no interviene: en modo dinámico el 'kid' es un GUID por emisión.
    /// </summary>
    Task<SigningCredentials> GetCredentialsAsync(TokenPurpose purpose);
}
