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
        private readonly IIntentoAccesoService _intentoAcceso;

        public LoginService(ILoginStrategyResolver resolver, IUserRepository userRepository,
            IIntentoAccesoService intentoAcceso)
        {
            _resolver = resolver;
            _userRepository = userRepository;
            _intentoAcceso = intentoAcceso;
        }

        public async Task<OperationResult<AuthResultDto>> AuthenticateAsync(LoginDto credencialesUsuario)
        {
            var email = (credencialesUsuario.Email ?? string.Empty).Trim();

            // 0. Bloqueo por fuerza bruta ANTES de tocar credenciales: el
            // mensaje es genérico (no revela si el email existe).
            var bloqueo = await _intentoAcceso.EvaluarBloqueoAsync(email);
            if (bloqueo.Bloqueado)
            {
                return OperationResult<AuthResultDto>.Fail(
                    $"Demasiados intentos fallidos. Inténtelo de nuevo en {bloqueo.MinutosRestantes} minuto(s).");
            }

            // Consulta con el email ya normalizado (trim): mismo flujo que el
            // bloqueo y el registro de intentos, y evita el CS8604 del
            // valor crudo del DTO.
            var user = await _userRepository.ObtenerPorEmailConRolAsync(email);
            if (user is null)
            {
                await _intentoAcceso.RegistrarIntentoAsync(email, null, false,
                    RegistroIntentosAcceso.FasePassword, RegistroIntentosAcceso.MotivoUsuarioNoExiste);
                return OperationResult<AuthResultDto>.Fail("El email y/o la contraseña son incorrectos.");
            }

            var estrategia = _resolver.Resolve(user.IdRolNavigation.Nombre);
            if (!estrategia.Success)
                return OperationResult<AuthResultDto>.Fail(estrategia.Message);

            var resultado = await estrategia.Data!.AuthenticateAsync(credencialesUsuario);

            // Registro de la fase password (éxitos y fallos). Con MFA, un
            // resultado correcto significa "credenciales válidas, código
            // pendiente": la fase Mfa la registra AuthService.CompletarMfaAsync.
            // Los fallos del resolver (configuración/roles) no se registran:
            // no son señal de fuerza bruta.
            await _intentoAcceso.RegistrarIntentoAsync(
                email,
                resultado.Success ? user.Id : null,
                resultado.Success,
                RegistroIntentosAcceso.FasePassword,
                resultado.Success ? null : RegistroIntentosAcceso.MotivoCredencialesInvalidas);

            return resultado;
        }
    }
}
