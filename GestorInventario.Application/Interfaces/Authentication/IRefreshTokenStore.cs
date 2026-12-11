using GestorInventario.Domain.enums;
using GestorInventario.Domain.enums.Auth;

namespace GestorInventario.Application.Interfaces.Authentication;


public interface IRefreshTokenStore
{
    Task RegisterAsync(int usuarioId, string jti, TimeSpan ttl);

   
    Task<RefreshTokenConsumption> ConsumeAsync(int usuarioId, string jti);

    Task RevokeAllAsync(int usuarioId);
}
