using GestorInventario.Application.Constants;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Domain.enums.Usuario;
using GestorInventario.Infrastructure.Authentication.Login;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestorInventario.Infrastructure.Authentication.Resolvers;

public class LoginStrategyResolver : ILoginStrategyResolver
{
    private readonly IServiceProvider _serviceProvider;
    private readonly EnvironmentConfig _environmentConfig;

    public LoginStrategyResolver(IConfiguration configuration, IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _environmentConfig = new EnvironmentConfig(configuration);
    }

    public OperationResult<ILoginStrategy> Resolve(string? userRole = null)
    {
        var mode = _environmentConfig.LoginMode;

        if (mode == LoginModes.Standard)
            return OperationResult<ILoginStrategy>.Ok(data: Crear<StandardLoginStrategy>());

        if (mode == LoginModes.Mfa)
            return OperationResult<ILoginStrategy>.Ok(data: Crear<MfaLoginStrategy>());

        if (mode == LoginModes.RoleBasedMfa)
            return ResolverPorRol(userRole);

        return OperationResult<ILoginStrategy>.Fail($"Modo de login no soportado: {mode}");
    }

    private OperationResult<ILoginStrategy> ResolverPorRol(string? userRole)
    {
       
        if (string.IsNullOrWhiteSpace(userRole))
            return OperationResult<ILoginStrategy>.Fail(
                "No se pudo determinar el rol del usuario para resolver la estrategia de login.");

        return string.Equals(userRole, Rol.Administrador.ToString(), StringComparison.OrdinalIgnoreCase)
            ? OperationResult<ILoginStrategy>.Ok(data: Crear<MfaLoginStrategy>())
            : OperationResult<ILoginStrategy>.Ok(data: Crear<StandardLoginStrategy>());
    }

    private ILoginStrategy Crear<T>() where T : ILoginStrategy =>
        ActivatorUtilities.CreateInstance<T>(_serviceProvider);
}
