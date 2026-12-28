namespace GestorInventario.Domain.enums.Auth;


public enum RefreshTokenConsumption
{
    Consumed = 0,
    ReusedOrExpired = 1,
  
    ConcurrentRenewal = 2
}
