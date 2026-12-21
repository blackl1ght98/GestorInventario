using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Services.Authentication
{
    public class LoginService : ILoginService
    {
        private readonly ILoginStrategyResolver _resolver;
        private readonly IUserRepository _userRepository;

        public LoginService(ILoginStrategyResolver resolver, IUserRepository userRepository)
        {
            _resolver = resolver;
            _userRepository = userRepository;
        }

        public async Task<OperationResult<AuthResultDto>> AuthenticateAsync(LoginDto credencialesUsuario)
        {
            var user = await _userRepository.ObtenerPorEmailConRolAsync(credencialesUsuario.Email);
            if (user is null)
            {
                return OperationResult<AuthResultDto>.Fail("El email y/o la contraseña son incorrectos.");
            }

            var estrategia = _resolver.Resolve(user.IdRolNavigation.Nombre);
            if (!estrategia.Success)
                return OperationResult<AuthResultDto>.Fail(estrategia.Message);

            return await estrategia.Data!.AuthenticateAsync(credencialesUsuario);
        }
    }
}