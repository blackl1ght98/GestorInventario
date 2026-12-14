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

        public async Task<OperationResult<(int usuarioId, string email)>> Login(string email, LoginDto model)
        {
            if (string.IsNullOrEmpty(model.Password) || model.Password.Length > PasswordPolicy.MaxLength)
            {
                return OperationResult<(int usuarioId, string email)>.Fail(
                    "El email y/o la contraseña son incorrectos.");
            }

            var login = await _userRepository.ObtenerEmail(email);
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
            var user = await _userRepository.ObtenerUsuarioPorId(id);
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
                    return OperationResult<int>.Fail(
                            "Número de intentos superado. Haga login de nuevo.")
                        with
                        {
                            ErrorCode = "auth_too_many_attempts"
                        };
                }

                var restantes = MaxAttempts - attempts;
                return OperationResult<int>.Fail(
                    $"Código incorrecto. Le quedan {restantes} intento(s).");
            }

            await _cache.RemoveAsync(attemptsKey);
            await _cache.RemoveAsync(codeKey);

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

        public async Task<OperationResult<string>> ChangePassword(string passwordAnterior, string passwordActual)
        {
            var errorContraseña = PasswordPolicy.Validate(passwordActual);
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
                return OperationResult<string>.Fail(
                    "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.");

            var user = await _userRepository.ObtenerEmail(email);

            if (user == null)
                return OperationResult<string>.Fail(
                    "Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.");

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


        private const int MaxReenvíosPorEmail = 3;
        private static readonly TimeSpan VentanaReenvío = TimeSpan.FromMinutes(10);
        private static readonly int MaxReenvíosTotales = 5;

        public async Task<OperationResult<string>> ReenviarConfirmacionAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
                return OperationResult<string>.Fail("El correo proporcionado no es válido.");

            // Rate limit por IP + email: evita que un atacante sature un buzón ajeno.
            var clientIp = _currentUserAccesor.GetClientIpAddress();
            var rateKey = $"ResendConfirm_{clientIp}_{email}";
            var rateStr = await _cache.GetStringAsync(rateKey);
            var rateCount = !string.IsNullOrEmpty(rateStr) && int.TryParse(rateStr, out var parsed)
                ? parsed
                : 0;

            if (rateCount >= MaxReenvíosPorEmail)
                return OperationResult<string>.Fail(
                    "Demasiadas solicitudes de reenvío. Inténtelo de nuevo más tarde.");

            var user = await _userRepository.ObtenerEmail(email);

            // No revelamos si el email existe ni si ya está confirmado.
            if (user == null || user.ConfirmacionEmail)
                return OperationResult<string>.Fail(
                    "Si el correo está registrado y sin confirmar, recibirás un nuevo enlace.");

            // Si el enlace actual aún no ha expirado, no reenviamos: esperamos a que caduque.
            if (user.EmailVerificationTokenExpiry.HasValue &&
                user.EmailVerificationTokenExpiry.Value > DateTime.UtcNow)
            {
                return OperationResult<string>.Fail(
                    "Ya tienes un enlace de confirmación activo. Revisa tu bandeja de entrada o espera a que expire.");
            }

            // Límite total de reenvíos por usuario para evitar abuso.
            var totalKey = $"ResendConfirm_Total_{user.Id}";
            var totalStr = await _cache.GetStringAsync(totalKey);
            var totalCount = !string.IsNullOrEmpty(totalStr) && int.TryParse(totalStr, out var parsedTotal)
                ? parsedTotal
                : 0;

            if (totalCount >= MaxReenvíosTotales)
                return OperationResult<string>.Fail(
                    "Has superado el número máximo de reenvíos. Contacta con el administrador.");

            // Enviamos nuevo enlace (EmailService genera el token y establece la expiración a 24h).
            var resultado = await _emailService.SendEmailAsyncRegister(
                new EmailDto { ToEmail = email }, user.Id);

            if (!resultado.Success)
                return OperationResult<string>.Fail("No se pudo enviar el correo de confirmación.");

            // Actualizamos contadores de rate limit y reenvíos totales.
            await _cache.SetStringAsync(rateKey, (rateCount + 1).ToString(), VentanaReenvío);
            await _cache.SetStringAsync(totalKey, (totalCount + 1).ToString(), TimeSpan.FromDays(30));

            return OperationResult<string>.Ok(
                "Se ha enviado un nuevo enlace de confirmación a tu correo.");
        }
    }
}