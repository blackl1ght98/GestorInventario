using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Infrastructure.Authentication.Login
{
    public class StandardLoginStrategy : ILoginStrategy
    {
        private readonly IAuthService _authService;
        private readonly IPolicyExecutor _policyExecutor;

        public StandardLoginStrategy(IAuthService authService, IPolicyExecutor policyExecutor)
        {
            _authService = authService;
            _policyExecutor = policyExecutor;
        }

        public async Task<OperationResult<AuthResultDto>> AuthenticateAsync(LoginDto model)
        {
            var user = await _policyExecutor.ExecutePolicyAsync(() => _authService.Login(model.Email, model));

            if (!user.Success || user.Data == null)
            {
                return OperationResult<AuthResultDto>.Fail(user.Message);
            }

            var response = new AuthResultDto
            {
                Id = user.Data.Id,
                RequiresMfa = false,
                
            };

            return OperationResult<AuthResultDto>.Ok(response, "Login exitoso");
        }
    }
}
