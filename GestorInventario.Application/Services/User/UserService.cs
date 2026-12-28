using System.ComponentModel.DataAnnotations;
using GestorInventario.Application.Constants;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Usuario;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Security;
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
        

        public UserService(
            IRoleRepository roleRepository,
            IHashService hashService,
            IEmailService emailService,
            IUserRepository userRepository,
            ILogger<UserService> logger,
            IRefreshTokenStore refreshTokenStore
          )
        {
            _roleRepository = roleRepository;
            _hashService = hashService;
            _emailService = emailService;
            _logger = logger;
            _userRepository = userRepository;
            _refreshTokenStore = refreshTokenStore;
        }

        public async Task<OperationResult<string>> CrearUsuarioAsync(RegisterUserDto model)
        {
            // El ViewModel ya valida el formato en MVC, pero el servicio también
            // puede llamarse desde otros flujos: validar aquí como red de seguridad.
            if (string.IsNullOrWhiteSpace(model.Email) ||
                !new EmailAddressAttribute().IsValid(model.Email))
                return OperationResult<string>.Fail("El correo electrónico no es válido.");

            if (await _userRepository.ExisteEmailAsync(model.Email))
                return OperationResult<string>.Fail("Ya existe un usuario con este correo electrónico.");

            var errorContraseña = PasswordPolicy.Validate(model.Password);
            if (errorContraseña is not null)
                return OperationResult<string>.Fail(errorContraseña);
            
            var esPrimerUsuario = !await _userRepository.AnyAsync();

            var nombreRol = esPrimerUsuario ? RolesConstants.Administrador :  RolesConstants.DefaultRegistro;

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
                        var correo = await _emailService.SendRegisterEmailAsync(
                            new EmailDto { ToEmail = model.Email }, usuario.Id);
                        if (!correo.IsSuccess)
                        {
                            _logger.LogWarning("No se pudo enviar el email de confirmación");
                            return  OperationResult<string>.Fail(correo.Message);
                        }
                            
                    }
                    return OperationResult<string>.Ok("Usuario creado correctamente");
                });
        }

        public async Task<OperationResult<string>> EditarUsuarioAsync(EditUserDto dto)
        {
            var resultado = await _userRepository.ObtenerUsuarioPorIdAsync(dto.Id);
            if (resultado is null)
                return OperationResult<string>.Fail();

            string emailActual = resultado.Email;
            bool cambioEmail = (emailActual != dto.Email);

            // Aplicar el resto de campos editables. El correo se gestiona aparte
            // porque su cambio pasa por PendingEmail y confirmación.
            resultado.NombreCompleto = dto.NombreCompleto;
            resultado.FechaNacimiento = dto.FechaNacimiento ?? default;
            resultado.Telefono = dto.Telefono!;
            resultado.Direccion = dto.Direccion;
            resultado.Ciudad = dto.Ciudad;
            resultado.CodigoPostal = dto.CodigoPostal;

            string mensajeRespuesta = "Edición realizada con éxito.";

            if (cambioEmail)
            {
                // 1. Guardamos el nuevo correo en la columna PENDIENTE, no en la oficial
                resultado.PendingEmail = dto.Email;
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
                        var correo = await _emailService.SendConfirmEmailAsync(
                            new EmailDto { ToEmail = dto.Email }, resultado.Id);

                        if (!correo.Success)
                        {
                            _logger.LogWarning("Error al enviar correo de confirmación: {Error}", correo.Message);
                            return  OperationResult<string>.Fail(correo.Message);
                        }
                        _logger.LogInformation("Correo de confirmación enviado al usuario {UserId}", resultado.Id);
                        // Revocar todas las sesiones activas tras cambiar el email
                        await _refreshTokenStore.RevokeAllAsync(resultado.Id);
                    }

                    return OperationResult<string>.Ok(mensajeRespuesta);
                });
        }

        public async Task<OperationResult<string>> EliminarUsuarioAsync(int id)
        {
            var usuario = await _userRepository.ObtenerUsuarioConDependenciasAsync(id);

            if (usuario is null)
                return OperationResult<string>.Fail();

            if (usuario.Pedidos.Any())
                return OperationResult<string>.Fail("El usuario no se puede eliminar porque tiene pedidos asociados");

            if (usuario.Proveedores.Any())
                return OperationResult<string>.Fail(
                    "El usuario no se puede eliminar porque tiene proveedores asociados");
            if (usuario.UserSubscription.Any())
            {
                return OperationResult<string>.Fail(
                    "El usuario no se puede eliminar porque tiene subscripciones asociados");
            }

            if (usuario.Notificacion.Any())
            {
                return OperationResult<string>.Fail(
                    "El usuario no se puede eliminar porque tiene notificaciones asociados");
            }
            var eliminar = await _userRepository.EliminarUsuarioAsync(usuario);
            if (!eliminar.Success)
            {
                return OperationResult<string>.Fail(eliminar.Message);
            }

            // Revocar todas las sesiones activas tras eliminar el usuario
            await _refreshTokenStore.RevokeAllAsync(id);

            return OperationResult<string>.Ok("Usuario eliminado correctamente");
        }

        public async Task<OperationResult<string>> ValidarRegistroAsync(ConfirmarTokenDto confirmacion)
        {
            var validacion = await ValidarTokenConfirmacionAsync(
                confirmacion.UserId, confirmacion.Token!, "confirmación", u => u.ConfirmacionEmail);
            if (!validacion.Success)
                return OperationResult<string>.Fail(validacion.Message);

            var usuarioDb = validacion.Data!;
            usuarioDb.ConfirmacionEmail = true;
            usuarioDb.EmailVerificationToken = null;
            await _userRepository.ActualizarUsuarioAsync(usuarioDb);

            return OperationResult<string>.Ok("Validacion exitosa");
        }

        public async Task<OperationResult<string>> ValidarCorreoAsync(ConfirmarTokenDto confirmacion)
        {
            var validacion = await ValidarTokenConfirmacionAsync(
                confirmacion.UserId, confirmacion.Token!, "cambio de email",
                u => u.ConfirmacionEmail && string.IsNullOrEmpty(u.PendingEmail));
            if (!validacion.Success)
                return OperationResult<string>.Fail(validacion.Message);

            var usuarioDb = validacion.Data!;

            // Si hay un correo pendiente de cambio, lo aplicamos oficialmente ahora
            if (!string.IsNullOrEmpty(usuarioDb.PendingEmail))
            {
                if (await _userRepository.ExisteEmailAsync(usuarioDb.PendingEmail))
                    return OperationResult<string>.Fail("Ya existe un usuario con este correo electrónico.");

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

        private async Task<OperationResult<Usuarios>> ValidarTokenConfirmacionAsync(
            int usuarioId, string token, string tipoToken, Func<Usuarios, bool> yaValidado)
        {
            var usuario = await _userRepository.ObtenerUsuarioPorIdAsync(usuarioId);
            if (usuario is null)
            {
                _logger.LogWarning("Intento de confirmar un usuario inexistente con ID {UserId}", usuarioId);
                return OperationResult<Usuarios>.Fail("Error al confirmar el usuario. Intentelo de nuevo mas tarde");
            }

            if (yaValidado(usuario))
            {
                _logger.LogInformation("Confirmación repetida para el usuario {UserId}", usuario.Id);
                return OperationResult<Usuarios>.Fail("Usuario ya validado");
            }

            if (usuario.EmailVerificationToken != token)
            {
                _logger.LogWarning("Token de {TipoToken} inválido para el usuario {UserId}", tipoToken, usuario.Id);
                return OperationResult<Usuarios>.Fail("Ocurrio un error al confirmar el usuario");
            }

            if (!usuario.EmailVerificationTokenExpiry.HasValue || usuario.EmailVerificationTokenExpiry.Value < DateTime.UtcNow)
            {
                _logger.LogWarning("Token de {TipoToken} expirado para el usuario {UserId}", tipoToken, usuario.Id);
                usuario.EmailVerificationToken = null;
                usuario.EmailVerificationTokenExpiry = null;
                await _userRepository.ActualizarUsuarioAsync(usuario);
                return OperationResult<Usuarios>.Fail($"El token de {tipoToken} ha expirado. Solicite uno nuevo.");
            }

            return OperationResult<Usuarios>.Ok(usuario);
        }


        public async Task<OperationResult<string>> CambiarEstadoUsuarioAsync(int id, bool activar)
        {
            var usuario = await _userRepository.ObtenerUsuarioPorIdAsync(id);
            if (usuario == null) return OperationResult<string>.Fail();

            usuario.BajaUsuario = !activar;

            return await _userRepository.ActualizarUsuarioAsync(usuario);
        }

    }
}