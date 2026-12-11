using GestorInventario.Application.Constants;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.User;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;


namespace GestorInventario.Application.Services.User
{
    public class UserService : IUserService
    {
        private readonly IRoleRepository _roleRepository;
        private readonly IHashService _hashService;
        private readonly IEmailService _emailService;
        private readonly ILogger<UserService> _logger;
        private readonly IUserRepository _userRepository;
        private readonly IRefreshTokenStore _refreshTokenStore;
        private readonly IHybridCacheService _cache;

        public UserService(
            IRoleRepository roleRepository,
            IHashService hashService,
            IEmailService emailService,
            IUserRepository user,
            ILogger<UserService> logger,
            IRefreshTokenStore refreshTokenStore,
            IHybridCacheService cache)
        {
            _roleRepository = roleRepository;
            _hashService = hashService;
            _emailService = emailService;
            _logger = logger;
            _userRepository = user;
            _refreshTokenStore = refreshTokenStore;
            _cache = cache;
        }

        public async Task<OperationResult<string>> CrearUsuarioAsync(RegisterUserDto model,
            string? rolSolicitado = null)
        {
            if (await _userRepository.ExisteEmailAsync(model.Email))
                return OperationResult<string>.Fail("Ya existe un usuario con este correo electrónico.");

            var errorContraseña = ValidarFortalezaContrasena(model.Password);
            if (errorContraseña is not null)
                return OperationResult<string>.Fail(errorContraseña);

            // Rate limiting: máximo 3 registros por email en 10 minutos
            var registroKey = $"RegistroIntentos_{model.Email}";
            var registrosStr = await _cache.GetStringAsync(registroKey);
            var registros = !string.IsNullOrEmpty(registrosStr) && int.TryParse(registrosStr, out var parsed)
                ? parsed
                : 0;

            if (registros >= 3)
                return OperationResult<string>.Fail("Demasiados registros desde este correo. Inténtelo más tarde.");

            var esPrimerUsuario = !await _userRepository.AnyAsync();

            var nombreRol = esPrimerUsuario
                ? RolesConstants.Administrador
                : (rolSolicitado ?? RolesConstants.DefaultRegistro);

            var rol = await _roleRepository.GetRolByNameAsync(nombreRol);
            if (rol is null)
            {
                _logger.LogCritical("Rol crítico '{Rol}' no encontrado en base de datos. ¿Se ejecutó el seed?",
                    nombreRol);
                return OperationResult<string>.Fail(
                    "Error de configuración en el sistema. Contacte con el administrador.");
            }

            var hash = _hashService.Hash(model.Password);
            var usuarioEf = UserMapper.MapToDto(model);
            usuarioEf.Password = hash.Hash;
            usuarioEf.Salt = hash.Salt;
            usuarioEf.IdRol = rol.Id;
            usuarioEf.FechaRegistro = DateTime.UtcNow;
            usuarioEf.ConfirmacionEmail = esPrimerUsuario;

            return await _userRepository.AgregarUsuarioAsync(usuarioEf)
                .BindAsync(async usuario =>
                {
                    if (!esPrimerUsuario)
                    {
                        var correo = await _emailService.SendEmailAsyncRegister(
                            new EmailDto { ToEmail = model.Email }, usuario.Id);
                        if (!correo.IsSuccess)
                            _logger.LogWarning("No se pudo enviar el email de confirmación");
                    }

                    var registrosStr = await _cache.GetStringAsync(registroKey);
                    var registros = !string.IsNullOrEmpty(registrosStr) && int.TryParse(registrosStr, out var parsed)
                        ? parsed
                        : 0;
                    await _cache.SetStringAsync(registroKey, (registros + 1).ToString(), TimeSpan.FromMinutes(10));

                    return OperationResult<string>.Ok("Usuario creado correctamente");
                });
        }

        public async Task<OperationResult<string>> EditarUsuarioAsync(EditUserDto userVm)
        {
            var resultado = await _userRepository.ObtenerUsuarioPorId(userVm.Id);
            if (resultado is null)
                return OperationResult<string>.Fail("Usuario no encontrado.");

            string emailActual = resultado.Email;
            bool cambioEmail = (emailActual != userVm.Email);


            string mensajeRespuesta = "Edición realizada con éxito.";

            if (cambioEmail)
            {
                // 1. Guardamos el nuevo correo en la columna PENDIENTE, no en la oficial
                resultado.PendingEmail = userVm.Email;
                // 2. REVERTIMOS temporalmente el Email oficial para que siga navegando con el viejo
                resultado.Email = emailActual;

                resultado.ConfirmacionEmail = false;
                mensajeRespuesta =
                    "Edición realizada con éxito. Como has cambiado tu correo electrónico, hemos enviado un enlace de confirmación a tu nueva dirección. Tu correo anterior seguirá activo hasta que verifiques el nuevo.";
            }

            return await _userRepository.ActualizarUsuarioAsync(resultado)
                .BindAsync(async mensaje =>
                {
                    if (cambioEmail)
                    {
                        // Pasamos el nuevo correo al servicio de envío de emails
                        var correo = await _emailService.SendEmailAsyncConfirmEmail(
                            new EmailDto { ToEmail = userVm.Email }, resultado.Id);

                        if (!correo.Success)
                            _logger.LogWarning("Error al enviar correo de confirmación: {Error}", correo.Message);
                        else
                            _logger.LogInformation("Correo de confirmación enviado al usuario {UserId}", resultado.Id);

                        // Revocar todas las sesiones activas tras cambiar el email
                        await _refreshTokenStore.RevokeAllAsync(resultado.Id);
                    }

                    return OperationResult<string>.Ok(mensajeRespuesta);
                });
        }

        public async Task<OperationResult<string>> EliminarUsuarioAsync(int id)
        {
            var usuario = await _userRepository.ObtenerUsuarioConProveedoresYPedidosAsync(id);

            if (usuario is null)
                return OperationResult<string>.Fail();

            if (usuario.Pedidos.Any())
                return OperationResult<string>.Fail("El usuario no se puede eliminar porque tiene pedidos asociados");

            if (usuario.Proveedores.Any())
                return OperationResult<string>.Fail(
                    "El usuario no se puede eliminar porque tiene proveedores asociados");
            var eliminar = await _userRepository.EliminarUsuarioAsync(usuario);
            if (!eliminar.Success)
            {
                return OperationResult<string>.Fail(eliminar.Message);
            }

            // Revocar todas las sesiones activas tras eliminar el usuario
            await _refreshTokenStore.RevokeAllAsync(id);

            return OperationResult<string>.Ok("Usuario eliminado correctamente");
        }

        public async Task<OperationResult<string>> ValidarRegistro(ConfirmRegistrationDto confirmar)
        {
            var usuarioDb = await _userRepository.ObtenerUsuarioPorId(confirmar.UserId);

            if (usuarioDb is null)
            {
                _logger.LogWarning("Intento de confirmar un usuario inexistente con ID {UserId}", confirmar.UserId);
                return OperationResult<string>.Fail("Error al confirmar el usuario. Intentelo de nuevo mas tarde");
            }

            if (usuarioDb.ConfirmacionEmail)
            {
                _logger.LogInformation("Confirmación repetida para el usuario {UserId}", usuarioDb.Id);
                return OperationResult<string>.Fail("Usuario ya validado");
            }

            if (usuarioDb.EmailVerificationToken != confirmar.Token)
            {
                _logger.LogWarning("Token de confirmación inválido para el usuario {UserId}", usuarioDb.Id);
                return OperationResult<string>.Fail("Ocurrio un error al confirmar el usuario");
            }

            if (!usuarioDb.EmailVerificationTokenExpiry.HasValue || usuarioDb.EmailVerificationTokenExpiry.Value < DateTime.UtcNow)
            {
                _logger.LogWarning("Token de confirmación expirado para el usuario {UserId}", usuarioDb.Id);
                usuarioDb.EmailVerificationToken = null;
                usuarioDb.EmailVerificationTokenExpiry = null;
                await _userRepository.ActualizarUsuarioAsync(usuarioDb);
                return OperationResult<string>.Fail("El token de confirmación ha expirado. Solicite uno nuevo.");
            }

            usuarioDb.ConfirmacionEmail = true;
            usuarioDb.EmailVerificationToken = null;
            await _userRepository.ActualizarUsuarioAsync(usuarioDb);

            return OperationResult<string>.Ok("Validacion exitosa");
        }

        public async Task<OperationResult<string>> ValidarCorreo(ConfirmEmail confirmar)
        {
            var usuarioDb = await _userRepository.ObtenerUsuarioPorId(confirmar.UserId);

            if (usuarioDb is null)
            {
                _logger.LogWarning("Intento de confirmar un usuario inexistente con ID {UserId}", confirmar.UserId);
                return OperationResult<string>.Fail("Error al confirmar el usuario. Intentelo de nuevo mas tarde");
            }

            if (usuarioDb.ConfirmacionEmail && string.IsNullOrEmpty(usuarioDb.PendingEmail))
            {
                _logger.LogInformation("Confirmación repetida para el usuario {UserId}", usuarioDb.Id);
                return OperationResult<string>.Fail("Usuario ya validado");
            }

            if (usuarioDb.EmailVerificationToken != confirmar.Token)
            {
                _logger.LogWarning("Token de cambio de email inválido para el usuario {UserId}", usuarioDb.Id);
                return OperationResult<string>.Fail("Ocurrio un error al confirmar el usuario");
            }

            if (!usuarioDb.EmailVerificationTokenExpiry.HasValue || usuarioDb.EmailVerificationTokenExpiry.Value < DateTime.UtcNow)
            {
                _logger.LogWarning("Token de cambio de email expirado para el usuario {UserId}", usuarioDb.Id);
                usuarioDb.EmailVerificationToken = null;
                usuarioDb.EmailVerificationTokenExpiry = null;
                await _userRepository.ActualizarUsuarioAsync(usuarioDb);
                return OperationResult<string>.Fail("El token de cambio de email ha expirado. Solicite uno nuevo.");
            }

            // Si hay un correo pendiente de cambio, lo aplicamos oficialmente ahora
            if (!string.IsNullOrEmpty(usuarioDb.PendingEmail))
            {
                usuarioDb.Email = usuarioDb.PendingEmail;
                usuarioDb.PendingEmail = null;
            }

            // Marcamos como confirmado y limpiamos el token
            usuarioDb.ConfirmacionEmail = true;
            usuarioDb.EmailVerificationToken = null;

            await _userRepository.ActualizarUsuarioAsync(usuarioDb);

            _logger.LogInformation("Correo electrónico actualizado y confirmado con éxito para el usuario {UserId}",
                usuarioDb.Id);
            return OperationResult<string>.Ok("Validacion y cambio de correo exitosos");
        }


        public async Task<OperationResult<string>> CambiarEstadoUsuarioAsync(int id, bool activar)
        {
            var usuario = await _userRepository.ObtenerUsuarioPorId(id);
            if (usuario == null) return OperationResult<string>.Fail();

            usuario.BajaUsuario = !activar;

            return await _userRepository.ActualizarUsuarioAsync(usuario);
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
    }
}