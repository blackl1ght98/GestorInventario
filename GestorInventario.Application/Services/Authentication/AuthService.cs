using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Authentication
{
    public class AuthService : IAuthService
    {
        private readonly IHashService _hashService;
        private readonly IUserRepository _userRepository;
        private readonly ICurrentUserAccessor _currentUserAccesor;
        private readonly ILogger<AuthService> _logger;
        private readonly IEmailService _emailService;
        private readonly IHybridCacheService _cache;
        private readonly IRefreshTokenStore _refreshTokenStore;

        public AuthService(IHashService hashService, IUserRepository userRepository, ICurrentUserAccessor currentUser,
            ILogger<AuthService> logger, IEmailService emailService, IHybridCacheService cache,
            IRefreshTokenStore refreshTokenStore)
        {
            _hashService = hashService;
            _userRepository = userRepository;
            _currentUserAccesor = currentUser;
            _logger = logger;
            _emailService = emailService;
            _cache = cache;
            _refreshTokenStore = refreshTokenStore;
        }

        private const int MaxLoginAttempts = 5;
        private const int LoginLockoutMinutes = 1;

        public async Task<OperationResult<(int usuarioId, string email)>> Login(string email, LoginDto model)
        {
            // Bloqueo por intentos fallidos: fuerza bruta contra cuentas de email.
            var attemptsKey = $"LoginAttempts_{email}";
            var attemptsStr = await _cache.GetStringAsync(attemptsKey);
            var attempts = !string.IsNullOrEmpty(attemptsStr) && int.TryParse(attemptsStr, out var parsed)
                ? parsed
                : 0;

            if (attempts >= MaxLoginAttempts)
            {
                // Ya está bloqueado: no renovar el TTL para que expire y se pueda reintentar.
                return OperationResult<(int usuarioId, string email)>.Fail("Numero de Intentos superado intentalo de nuevo dentro de 15 minutos.");
            }

            var login = await _userRepository.ObtenerEmail(email);
            if (login == null)
            {
                // Cuenta inexistente: contamos el intento de igual forma para no revelar si el email existe.
                await RegistrarIntentoFallidoLogin(attemptsKey, attempts);
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos. ");
            }

            if (!login.ConfirmacionEmail)
            {
                await RegistrarIntentoFallidoLogin(attemptsKey, attempts);
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "Por favor, confirma tu correo electrónico antes de iniciar sesión.");
            }

            if (login.BajaUsuario)
            {
                await RegistrarIntentoFallidoLogin(attemptsKey, attempts);
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "Su usuario ha sido dado de baja, contacte con el administrador.");
            }

            var resultadoHash = _hashService.Hash(model.Password, login.Salt);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(login.Password ?? string.Empty),
                    Encoding.UTF8.GetBytes(resultadoHash.Hash ?? string.Empty)))
            {
                await RegistrarIntentoFallidoLogin(attemptsKey, attempts);
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos.");
            }

            // Éxito: resetear contador de intentos fallidos.
            await _cache.RemoveAsync(attemptsKey);

            return OperationResult<(int usuarioId, string email)>.Ok((login.Id, login.Email));
        }

        private async Task RegistrarIntentoFallidoLogin(string attemptsKey, int attemptsPrevios)
        {
            var nuevosIntentos = attemptsPrevios + 1;
            await _cache.SetStringAsync(
                attemptsKey,
                nuevosIntentos.ToString(),
                TimeSpan.FromMinutes(LoginLockoutMinutes));
        }

        public async Task<OperationResult<string>> SetNewPasswordAsync(SetNewPasswordDto cambio)
        {
            var resultadoValidacion = await ValidarTokenAsync(cambio.UserId, cambio.Token);
            if (!resultadoValidacion.Success)
                return OperationResult<string>.Fail(resultadoValidacion.Message);

            if (string.IsNullOrEmpty(cambio.Password))
                return OperationResult<string>.Fail("La contraseña no puede estar vacía");

            var usuarioDB = resultadoValidacion.Data!;

            var resultadoHashTemp = _hashService.Hash(cambio.TemporaryPassword, usuarioDB.ResetTokenSalt);
            if (usuarioDB.TemporaryPassword != resultadoHashTemp.Hash)
                return OperationResult<string>.Fail("La contraseña temporal no es válida");

            var resultadoHash = _hashService.Hash(cambio.Password);
            usuarioDB.Password = resultadoHash.Hash;
            usuarioDB.Salt = resultadoHash.Salt;

            // Invalidar todo tras un cambio exitoso
            usuarioDB.EmailVerificationToken = null;
            usuarioDB.TemporaryPassword = null;
            usuarioDB.ResetTokenSalt = null;
            usuarioDB.FechaExpiracionContrasenaTemporal = null;
            usuarioDB.ResetTokenUsed = true;

            await _userRepository.ActualizarUsuarioAsync(usuarioDB);
            await _refreshTokenStore.RevokeAllAsync(usuarioDB.Id);
            return OperationResult<string>.Ok("Contraseña cambiada con exito");
        }

        private async Task<OperationResult<Usuarios>> ValidarTokenAsync(int userId, string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return OperationResult<Usuarios>.Fail("El token no es valido");

            if (userId <= 0)
                return OperationResult<Usuarios>.Fail("El usuario no es valido");

            var usuario = await _userRepository.ObtenerUsuarioPorId(userId);
            if (usuario == null)
                return OperationResult<Usuarios>.Fail();

            if (string.IsNullOrEmpty(usuario.EmailVerificationToken) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(usuario.EmailVerificationToken),
                    Encoding.UTF8.GetBytes(token)))
            {
                return OperationResult<Usuarios>.Fail("El token no es valido");
            }

            if (usuario.FechaExpiracionContrasenaTemporal < DateTime.UtcNow)
            {
                usuario.FechaExpiracionContrasenaTemporal = null;
                usuario.TemporaryPassword = null;
                usuario.EmailVerificationToken = null;
                await _userRepository.ActualizarUsuarioAsync(usuario);
                return OperationResult<Usuarios>.Fail(
                    "El enlace y contraseña temporal han expirado. Solicite una nueva");
            }

            return OperationResult<Usuarios>.Ok(usuario);
        }

        public async Task<OperationResult<string>> ChangePassword(string passwordAnterior, string passwordActual)
        {
            var errorContraseña = ValidarFortalezaContrasena(passwordActual);
            if (errorContraseña is not null)
                return OperationResult<string>.Fail(errorContraseña);

            var usuarioId = _currentUserAccesor.GetCurrentUserId();
            var usuarioDB = await _userRepository.ObtenerUsuarioPorId(usuarioId);
            if (usuarioDB == null)
            {
                return OperationResult<string>.Fail();
            }

            var anteriorpass = _hashService.Hash(passwordAnterior, usuarioDB.Salt);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(usuarioDB.Password ?? string.Empty),
                    Encoding.UTF8.GetBytes(anteriorpass.Hash ?? string.Empty)))
            {
                return OperationResult<string>.Fail("Contraseña anterior incorrecta");
            }

            var actualPassword = _hashService.Hash(passwordActual);
            usuarioDB.Password = actualPassword.Hash;
            usuarioDB.Salt = actualPassword.Salt;
            await _userRepository.ActualizarUsuarioAsync(usuarioDB);
            await _refreshTokenStore.RevokeAllAsync(usuarioDB.Id);

            return OperationResult<string>.Ok("Contraseña cambiada con exito");
        }

        private static string? ValidarFortalezaContrasena(string? password)
        {
            if (string.IsNullOrWhiteSpace(password))
                return "La contraseña es requerida.";

            if (password.Length < 8)
                return "La contraseña debe tener al menos 8 caracteres.";

            if (!password.Any(char.IsUpper))
                return "La contraseña debe contener al menos una letra mayúscula.";

            if (!password.Any(char.IsLower))
                return "La contraseña debe contener al menos una letra minúscula.";

            if (!password.Any(char.IsDigit))
                return "La contraseña debe contener al menos un número.";

            if (!password.Any(c => !char.IsLetterOrDigit(c)))
                return "La contraseña debe contener al menos un carácter especial (!@#$%^&* etc.).";

            return null;
        }

        public async Task<OperationResult<RestoresPasswordDto>> PrepareRestorePassModel(int userId, string token)
        {
            try
            {
                var resultado = await ValidarTokenAsync(userId, token);
                if (!resultado.Success)
                    return OperationResult<RestoresPasswordDto>.Fail(resultado.Message);
                var res = new RestoresPasswordDto
                {
                    Token = token,
                    UserId = userId,
                };
                return OperationResult<RestoresPasswordDto>.Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al validar el token de restauración de contraseña");
                return OperationResult<RestoresPasswordDto>.Fail(
                    "El servidor tardó mucho en responder, inténtelo de nuevo más tarde");
            }
        }

        public async Task<OperationResult<string>> EnviarCorreoResetAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                return OperationResult<string>.Fail("El correo proporcionado no es valido");

            var user = await _userRepository.ObtenerEmail(email);

            if (user == null)
                return OperationResult<string>.Fail("No existe ningún usuario con ese correo");

            var userEmail = await _emailService.SendEmailAsyncResetPassword(new EmailDto
            {
                ToEmail = email
            }, user.Id);

            if (!userEmail.Success)
                _logger.LogWarning("Fallo enviando correo de restablecimiento al usuario {UserId}: {Reason}",
                    user.Id, userEmail.Message);
            else
                _logger.LogInformation("Correo de restablecimiento enviado al usuario {UserId}", user.Id);

            return OperationResult<string>.Ok("Email enviado");
        }

        public async Task<OperationResult<int>> CompletarMfaAsync(string userId, string codigo)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(codigo) ||
                !int.TryParse(userId, out var id))
                return OperationResult<int>.Fail("Datos de verificación inválidos.");

            const int MaxAttempts = 3;

            var clientIp = _currentUserAccesor.GetClientIpAddress();
            var attemptsKey = $"MFA_Attempts_{clientIp}_{id}";
            var codeKey = $"MFA_{id}";

            // Validar al usuario antes de consumir el código: un userId forjado
            // no debe poder borrar el código de otro usuario.
            var user = await _userRepository.ObtenerUsuarioPorId(id);
            if (user is null)
                return OperationResult<int>.Fail("Usuario de verificación inválido.");

            var attemptsStr = await _cache.GetStringAsync(attemptsKey);
            var attempts = !string.IsNullOrEmpty(attemptsStr) && int.TryParse(attemptsStr, out var parsed)
                ? parsed
                : 0;

            if (attempts >= MaxAttempts)
            {
                await _cache.RemoveAsync(codeKey);
                await _cache.RemoveAsync(attemptsKey);
                return OperationResult<int>.Fail(
                    "Número de intentos superado. Haga login de nuevo.");
            }

            var cachedCode = await _cache.GetStringAsync(codeKey);
            var codigoCorrecto = cachedCode is not null &&
                CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(cachedCode),
                    Encoding.UTF8.GetBytes(codigo));

            if (!codigoCorrecto)
            {
                attempts++;
                await _cache.SetStringAsync(attemptsKey, attempts.ToString(), TimeSpan.FromMinutes(5));

                if (attempts >= MaxAttempts)
                {
                    await _cache.RemoveAsync(codeKey);
                    await _cache.RemoveAsync(attemptsKey);
                    return OperationResult<int>.Fail(
                        "Número de intentos superado. Haga login de nuevo.");
                }

                var restantes = MaxAttempts - attempts;
                return OperationResult<int>.Fail(
                    $"Código incorrecto. Le quedan {restantes} intento(s).");
            }

            await _cache.RemoveAsync(attemptsKey);
            await _cache.RemoveAsync(codeKey);

            return OperationResult<int>.Ok(user.Id, "MFA verificado correctamente.");
        }
    }
}