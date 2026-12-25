using System.Security.Cryptography;
using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.enums.Email;
using GestorInventario.Infrastructure.Notifications.Email.EmailViewmodel;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Notifications.Email.EmailService
{
    public class EmailService : IEmailService
    {
        private readonly ILogger<EmailService> _logger;
        private readonly IPasswordResetService _password;
        private readonly IBaseEmail _baseemail;
        private readonly IUrlService _urlService;
        private readonly IUserRepository _userRepository;

        public EmailService(
            ILogger<EmailService> logger, IBaseEmail baseEmail,
            IPasswordResetService pass, IUrlService url, IUserRepository userRepository)
        {
            _logger = logger;

            _password = pass;
            _baseemail = baseEmail;
            _urlService = url;
            _userRepository = userRepository;
        }

        public async Task<OperationResult<string>> SendRegisterEmailAsync(EmailDto userDataRegister, int usuarioId)
        {
            try
            {
                // Generar token
                string textoEnlace = GenerateSecureToken();
                var resultadoToken = await ActualizarEmailVerificationTokenAsync(usuarioId, textoEnlace);
                if (!resultadoToken.Success)
                {
                    return OperationResult<string>.Fail("Error al actualizar el token de verificación");
                }

                // Construir el enlace de recuperación
                var model = new RegisterEmailViewmodel
                {
                    RecoveryLink = _urlService.BuildUrl(
                        $"/user/confirm-registration/{usuarioId}/{textoEnlace}?redirect=true"),
                };
                var enviado = await _baseemail.BuildEmailAsync(userDataRegister.ToEmail, "Confirmar Email",
                    EmailView.RegisterConfirmation, model);
                if (!enviado)
                {
                    return OperationResult<string>.Fail("Error al enviar el email");
                }

                return OperationResult<string>.Ok("Operacion realizada con exito");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de confirmación de registro a {ToEmail}", userDataRegister.ToEmail);
                return OperationResult<string>.Fail("Error al enviar el email");
            }
        }

        public async Task<OperationResult<string>> SendConfirmEmailAsync(EmailDto userDataRegister, int usuarioId)
        {
            try
            {
                // Generar token
                string textoEnlace = GenerateSecureToken();
                var resultadoToken = await ActualizarEmailVerificationTokenAsync(usuarioId, textoEnlace);
                if (!resultadoToken.Success)
                {
                    return OperationResult<string>.Fail("Error al actualizar el token de verificación");
                }

                // Construir el enlace de recuperación
                var model = new RegisterEmailViewmodel
                {
                    RecoveryLink = _urlService.BuildUrl(
                        $"/user/confirm-change-email/{usuarioId}/{textoEnlace}?redirect=true"),
                };
                var enviado = await _baseemail.BuildEmailAsync(userDataRegister.ToEmail, "Confirmar Email",
                    EmailView.ConfirmEmail, model);
                if (!enviado)
                {
                    return OperationResult<string>.Fail("Error al enviar el email");
                }

                return OperationResult<string>.Ok("Operacion realizada con exito");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de confirmación a {ToEmail}", userDataRegister.ToEmail);
                return OperationResult<string>.Fail("Error al enviar el email");
            }
        }

        private static string GenerateSecureToken(int byteLength = 32)
        {
            var bytes = new byte[byteLength];
            RandomNumberGenerator.Fill(bytes);
            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        public async Task<OperationResult<string>> SendPasswordResetEmailAsync(EmailDto userDataResetPassword,
            int usuarioId)
        {
            try
            {
                // 1. Llamada al repositorio para toda la lógica de BD
                var resultado = await _password.GenerarPasswordTemporalAsync(userDataResetPassword.ToEmail);

                if (!resultado.Success)
                {
                    return OperationResult<string>.Fail(resultado.Message);
                }

                string textoEnlace = GenerateSecureToken();
              var actualizar=  await ActualizarEmailVerificationTokenAsync(usuarioId, textoEnlace);
              if (!actualizar.Success)
              {
                  return OperationResult<string>.Fail(actualizar.Message);
              }
                // 2. Solo preparar el modelo y enviar el correo
                var model = new ResetPasswordEmailViewmodel
                {
                    RecoveryLink =
                        _urlService.BuildUrl($"/auth/restore-password/{usuarioId}/{textoEnlace}?redirect=true"),
                    TemporaryPassword = resultado.Data
                };
                var enviado = await _baseemail.BuildEmailAsync(userDataResetPassword.ToEmail, "Recuperar Contraseña",
                    EmailView.PasswordReset, model);
                if (!enviado)
                {
                    return OperationResult<string>.Fail("Error al enviar el email");
                }

                return OperationResult<string>.Ok(userDataResetPassword.ToEmail,"Envio de correo exitoso" );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enviando email de restablecimiento a {ToEmail}", userDataResetPassword.ToEmail);
                return OperationResult<string>.Fail("Error al enviar el email");
            }
        }

        public async Task<OperationResult<string>> SendLowStockEmailAsync(EmailDto correo, LowStockEmailData producto)
        {
            // Crear el modelo para la vista del correo electrónico
            var model = new LowStockViewmodel
            {
                NombreProducto = producto.NombreProducto,
                Cantidad = producto.Cantidad,
            };
            var enviado = await _baseemail.BuildEmailAsync(correo.ToEmail, "Alerta: Bajo stock de product",
                EmailView.LowStock, model);
            if (!enviado)
            {
                return OperationResult<string>.Fail("Error al enviar el email");
            }

            return OperationResult<string>.Ok("Envio realizado con exito");
        }

        public async Task<OperationResult<string>> SendInvoiceEmailAsync(EmailDto correo, string id)
        {
            // Crear el modelo para la vista del correo electrónico
            var model = new InvoiceViewmodel
            {
                IdPago = id,
                EnlaceDescarga = _urlService.BuildUrl($"/Facturas/DownloadInvoice?id={id}"),
            };
            var enviado = await _baseemail.BuildEmailAsync(correo.ToEmail, "Descargar factura", EmailView.Invoice, model);
            if (!enviado)
            {
                return OperationResult<string>.Fail("Error al enviar el correo");
            }

            return OperationResult<string>.Ok("Envio exitoso");
        }

        public async Task<OperationResult<string>> EnviarEmailSolicitudRembolsoAsync(EmailReembolsoAprobadoDto correo)
        {
            var administradores = await _userRepository.ObtenerEmailsAdministradoresAsync();

            // Validar contenido, no solo null
            if (administradores is null || administradores.Count == 0)
                return OperationResult<string>.Fail("No hay administradores para notificar.");

            // Limpiar: nulls, vacíos, duplicados
            var destinatarios = administradores
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (destinatarios.Count == 0)
                return OperationResult<string>.Fail("No hay emails válidos de administradores.");

            var model = new EmailRefundViewmodel
            {
                NumeroPedido = correo.NumeroPedido,
                NombreCliente = correo.NombreCliente,
                EmailCliente = correo.EmailCliente,
                FechaRembolso = correo.FechaRembolso,
                CantidadADevolver = correo.CantidadADevolver,
                MotivoRembolso = correo.MotivoRembolso,
                Productos = correo.Productos
            };


            var enviados = 0;
            var fallidos = new List<string>();

            foreach (var adminEmail in destinatarios)
            {
                try
                {
                    var ok = await _baseemail.BuildEmailAsync(
                        adminEmail,
                        "Solicitud de rembolso",
                        EmailView.RefundRequest,
                        model);

                    if (ok) enviados++;
                    else fallidos.Add(adminEmail);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Fallo enviando email de reembolso a un administrador");
                    fallidos.Add(adminEmail);
                }
            }

            if (enviados == 0)
                return OperationResult<string>.Fail("No se pudo enviar el email a ningún administrador.");

            if (fallidos.Count > 0)
            {
                _logger.LogWarning("Email de reembolso enviado a {Enviados} de {Total}. Fallidos: {FallidosCount}",
                    enviados, destinatarios.Count, fallidos.Count);

                return OperationResult<string>.Ok(
                    $"Email enviado a {enviados} de {destinatarios.Count} administradores.");
            }

            return OperationResult<string>.Ok("Email enviado con éxito.");
        }

        public async Task<OperationResult<string>> EnviarNotificacionRembolsoAsync(EmailReembolsoAprobadoDto correo)
        {
            try
            {
                var viewmodel = new RefundApprovedViewmodel
                {
                    NumeroPedido = correo.NumeroPedido,
                    NombreCliente = correo.NombreCliente,
                    EmailCliente = correo.EmailCliente,
                    FechaRembolso = correo.FechaRembolso,
                    CantidadADevolver = correo.CantidadADevolver,
                    MotivoRembolso = correo.MotivoRembolso,
                    Productos = correo.Productos,
                    EsReembolsoTotal = correo.EsReembolsoTotal
                };
                var enviado = await _baseemail.BuildEmailAsync(correo.EmailCliente,
                    $"Tu reembolso para el pedido #{correo.NumeroPedido} ha sido aprobado", EmailView.RefundApproved,
                    viewmodel);
                if (!enviado)
                {
                    return OperationResult<string>.Fail("Error al enviar el correo");
                }

                return OperationResult<string>.Ok("Envio exitoso");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo enviando la notificación");
                throw;
            }
        }

        public async Task<OperationResult<string>> SendMfaCodeEmailAsync(string correo, string codigo)
        {
            try
            {
                var viewmodel = new OTPCode
                {
                    Email = correo,
                    OTP = codigo
                };
                var enviado = await _baseemail.BuildEmailAsync(correo, "Codigo OTP", EmailView.OtpCode, viewmodel);
                if (!enviado)
                {
                    return OperationResult<string>.Fail("Error al enviar el correo");
                }

                return OperationResult<string>.Ok("Correo enviado con exito");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo enviando el código MFA");
                throw;
            }
        }

        private async Task<OperationResult<string>> ActualizarEmailVerificationTokenAsync(int userId, string token)
        {
            var usuario = await _userRepository.ObtenerUsuarioPorIdAsync(userId);
            if (usuario == null)
                return OperationResult<string>.Fail();

            usuario.EmailVerificationToken = token;
            usuario.EmailVerificationTokenExpiry = DateTime.UtcNow.AddHours(24);
            await _userRepository.ActualizarUsuarioAsync(usuario);
            return OperationResult<string>.Ok("Token actualizado correctamente");
        }
    }
}