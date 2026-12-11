namespace GestorInventario.Application.Interfaces.Authentication;

public enum RefreshTokenConsumption
{
    Consumed = 0,
    ReusedOrExpired = 1,
    /// <summary>Otro request acaba de rotar el token: no es reuso malicioso.</summary>
    ConcurrentRenewal = 2
}

/// <summary>
/// Registro de los refresh tokens vigentes, identificados por su 'jti'.
/// Permite consumirlos una sola vez y detectar reuso.
/// </summary>
public interface IRefreshTokenStore
{
    Task RegisterAsync(int usuarioId, string jti, TimeSpan ttl);

    /// <summary>Consume el token de forma atómica: solo uno de los concurrentes gana.</summary>
    Task<RefreshTokenConsumption> ConsumeAsync(int usuarioId, string jti);

    Task RevokeAllAsync(int usuarioId);
}
