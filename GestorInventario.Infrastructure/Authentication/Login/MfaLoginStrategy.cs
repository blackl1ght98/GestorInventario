using System.Security.Cryptography;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Infrastructure.Authentication.Login
{
    public class MfaLoginStrategy : ILoginStrategy
    {
        private readonly IAuthService _authService;
        private readonly IPolicyExecutor _policyExecutor;
        private readonly IHybridCacheService _cache;
        private readonly IEmailService _emailService;

        public MfaLoginStrategy(IAuthService authService, IPolicyExecutor policyExecutor, IHybridCacheService cache, IEmailService emailService)
        {
            _authService = authService;
            _policyExecutor = policyExecutor;
            _cache = cache;
            _emailService = emailService;
        }

        public async Task<OperationResult<AuthResultDto>> AuthenticateAsync(LoginDto model)
        {
            var user = await _policyExecutor.ExecutePolicyAsync(() => _authService.LoginAsync(model));

            if (!user.Success)
            {
                return OperationResult<AuthResultDto>.Fail(user.Message);
            }

            string mfaCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            await _cache.SetStringAsync($"MFA_{user.Data.usuarioId}", mfaCode, TimeSpan.FromMinutes(5));
          var envio=  await _emailService.SendMfaCodeEmailAsync(user.Data.email, mfaCode);
          if (!envio.Success)
          {
              return OperationResult<AuthResultDto>.Fail(envio.Message);
          }
            var response = new AuthResultDto
            {
                Id = user.Data.usuarioId,
                RequiresMfa = true
            };

            // Retornamos un OK, pero indicamos que REQUIERE MFA 
            return OperationResult<AuthResultDto>.Ok(response, "Código MFA enviado");
        }
    }
}
