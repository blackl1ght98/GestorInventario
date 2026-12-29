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
using GestorInventario.Shared.Security;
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
        private readonly IIntentoAccesoService _intentoAcceso;

        public AuthService(IHashService hashService, IUserRepository userRepository, ICurrentUserAccessor currentUser,
            ILogger<AuthService> logger, IEmailService emailService, IHybridCacheService cache,
            IRefreshTokenStore refreshTokenStore, IIntentoAccesoService intentoAcceso)
        {
            _hashService = hashService;
            _userRepository = userRepository;
            _currentUserAccesor = currentUser;
            _logger = logger;
            _emailService = emailService;
            _cache = cache;
            _refreshTokenStore = refreshTokenStore;
            _intentoAcceso = intentoAcceso;
        }

        public async Task<OperationResult<(int usuarioId, string email)>> LoginAsync(LoginDto model)
        {
            if (string.IsNullOrEmpty(model.Password) || model.Password.Length > PasswordPolicy.MaxLength)
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos.");
            }

            var login = await _userRepository.ObtenerEmailAsync(model.Email);
            if (login == null)
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos.");
            }

            if (!login.ConfirmacionEmail)
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "Por favor, confirma tu correo electrónico antes de iniciar sesión.");
            }

            if (login.BajaUsuario)
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "Su usuario ha sido dado de baja, contacte con el administrador.");
            }

            var resultadoHash = _hashService.Hash(model.Password, login.Salt);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(login.Password ?? string.Empty),
                    Encoding.UTF8.GetBytes(resultadoHash.Hash ?? string.Empty)))
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos.");
            }

            return OperationResult<(int usuarioId, string email)>.Ok((login.Id, login.Email));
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
            var user = await _userRepository.ObtenerUsuarioPorIdAsync(id);
            if (user is null)
                return OperationResult<int>.Fail();

            var attemptsStr = await _cache.GetStringAsync(attemptsKey);
            var attempts = !string.IsNullOrEmpty(attemptsStr) && int.TryParse(attemptsStr, out var parsed)
                ? parsed
                : 0;

            if (attempts >= MaxAttempts)
            {
                await _cache.RemoveAsync(codeKey);
                await _cache.RemoveAsync(attemptsKey);
                await _intentoAcceso.RegistrarIntentoAsync(user.Email, user.Id, false,
                    RegistroIntentosAcceso.FaseMfa, RegistroIntentosAcceso.MotivoIntentosMfaSuperados);
                return OperationResult<int>.Fail(
                        "Número de intentos superado. Haga login de nuevo.")
                    with
                    {
                        ErrorCode = "auth_too_many_attempts"
                    };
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
                    await _intentoAcceso.RegistrarIntentoAsync(user.Email, user.Id, false,
                        RegistroIntentosAcceso.FaseMfa, RegistroIntentosAcceso.MotivoIntentosMfaSuperados);
                    return OperationResult<int>.Fail(
                            "Número de intentos superado. Haga login de nuevo.")
                        with
                        {
                            ErrorCode = "auth_too_many_attempts"
                        };
                }

                var restantes = MaxAttempts - attempts;
                await _intentoAcceso.RegistrarIntentoAsync(user.Email, user.Id, false,
                    RegistroIntentosAcceso.FaseMfa, RegistroIntentosAcceso.MotivoCodigoMfaInvalido);
                return OperationResult<int>.Fail(
                    $"Código incorrecto. Le quedan {restantes} intento(s).");
            }

            await _cache.RemoveAsync(attemptsKey);
            await _cache.RemoveAsync(codeKey);

            await _intentoAcceso.RegistrarIntentoAsync(user.Email, user.Id, true,
                RegistroIntentosAcceso.FaseMfa);

            return OperationResult<int>.Ok(user.Id, "MFA verificado correctamente.");
        }

        public async Task<OperationResult<string>> SetNewPasswordAsync(SetNewPasswordDto cambio)
        {
            var resultadoValidacion = await ValidarTokenAsync(cambio.UserId, cambio.Token);
            if (!resultadoValidacion.Success)
                return OperationResult<string>.Fail(resultadoValidacion.Message);

            var errorContraseña = PasswordPolicy.Validate(cambio.Password);
            if (errorContraseña is not null)
                return OperationResult<string>.Fail(errorContraseña);

            var usuarioDB = resultadoValidacion.Data!;

            var resultadoHashTemp = _hashService.Hash(cambio.TemporaryPassword!, usuarioDB.ResetTokenSalt!);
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

            var usuario = await _userRepository.ObtenerUsuarioPorIdAsync(userId);
            if (usuario == null)
                return OperationResult<Usuarios>.Fail();

            if (string.IsNullOrEmpty(usuario.EmailVerificationToken) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(usuario.EmailVerificationToken),
                    Encoding.UTF8.GetBytes(token)))
            {
                return OperationResult<Usuarios>.Fail("El token no es valido");
            }

            if (!usuario.FechaExpiracionContrasenaTemporal.HasValue ||
                usuario.FechaExpiracionContrasenaTemporal.Value < DateTime.UtcNow)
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

        public async Task<OperationResult<string>> ChangePasswordAsync(string passwordAnterior, string passwordActual)
        {
            var errorContraseña = PasswordPolicy.Validate(passwordActual);
            if (errorContraseña is not null)
                return OperationResult<string>.Fail(errorContraseña);

            var usuarioId = _currentUserAccesor.GetCurrentUserId();
            var usuarioDB = await _userRepository.ObtenerUsuarioPorIdAsync(usuarioId);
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

        public async Task<OperationResult<RestorePasswordDto>> PrepareRestorePassModelAsync(int userId, string token)
        {
            try
            {
                var resultado = await ValidarTokenAsync(userId, token);
                if (!resultado.Success)
                    return OperationResult<RestorePasswordDto>.Fail(resultado.Message);
                var res = new RestorePasswordDto
                {
                    Token = token,
                    UserId = userId,
                };
                return OperationResult<RestorePasswordDto>.Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al validar el token de restauración de contraseña");
                return OperationResult<RestorePasswordDto>.Fail(
                    "El servidor tardó mucho en responder, inténtelo de nuevo más tarde");
            }
        }

        public async Task<OperationResult<string>> EnviarCorreoResetAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                return OperationResult<string>.Fail(
                    "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.");

            var user = await _userRepository.ObtenerEmailAsync(email);

            if (user == null)
                return OperationResult<string>.Fail("Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.");

            var userEmail = await _emailService.SendPasswordResetEmailAsync(new EmailDto
            {
                ToEmail = email
            }, user.Id);

            if (!userEmail.Success)
            {
                _logger.LogWarning("Fallo enviando correo de restablecimiento al usuario {UserId}: {Reason}",
                    user.Id, userEmail.Message);
                return OperationResult<string>.Fail(userEmail.Message);
            }
            _logger.LogInformation("Correo de restablecimiento enviado al usuario {UserId}", user.Id);
            return OperationResult<string>.Ok("Email enviado");
        }
    }
}