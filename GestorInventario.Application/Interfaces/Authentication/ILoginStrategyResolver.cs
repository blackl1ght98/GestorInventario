using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Authentication;

public interface ILoginStrategyResolver
{
    OperationResult<ILoginStrategy> Resolve(string? userRole = null);
}
