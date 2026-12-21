using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Domain.enums.Email;
using GestorInventario.Infrastructure.Configuration;
using GestorInventario.Shared.Utilities;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;
using MimeKit.Text;
using RazorLight;

namespace GestorInventario.Infrastructure.Notifications.Email.EmailServices
{
    public class BaseEmail : IBaseEmail
    {
        private readonly RazorLightEngine _razorEngine;
        private readonly string _templatesRoot;
        private readonly EnvironmentConfig _environmentConfig;
        private readonly ILogger<BaseEmail> _logger;

        public BaseEmail(
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger<BaseEmail> logger)
        {
            _logger = logger;
            _templatesRoot = ResolverCarpetaPlantillas(environment);
            _environmentConfig = new EnvironmentConfig(configuration);
            _razorEngine = new RazorLightEngineBuilder()
                .UseFileSystemProject(_templatesRoot)
                .UseMemoryCachingProvider()
                .Build();
        }

        private static string ResolverCarpetaPlantillas(IHostEnvironment environment) =>
            FilePathLocator.RequireDirectoryContainingFiles(
                FilePathLocator.Combine(
                    AppContext.BaseDirectory, "Notifications", "Email", "ViewsEmailService"),
                new[] { AppContext.BaseDirectory, environment.ContentRootPath },
                EmailViewExtensions.ViewFileNames.ToArray());

        public async Task<bool> BuildEmailAsync(string correo, string subject, EmailView view, object model)
        {
            var email = new MimeMessage();
            var username = _environmentConfig.EmailUser;
            var password = _environmentConfig.EmailPassword;
            email.From.Add(MailboxAddress.Parse(username));
            email.To.Add(MailboxAddress.Parse(correo));
            email.Subject = subject;

            // view.ToViewName() devuelve "ViewsEmailService/ViewOtpCode"
            // Como ya estamos dentro de la carpeta ViewsEmailService en el root,
            // necesitamos extraer solo el nombre del archivo "ViewOtpCode"
            var fileName = Path.GetFileName(view.ToViewName());
            var templateKey = fileName + ".cshtml";

            try
            {
                // Usamos la clave relativa al root configurado
                var html = await _razorEngine.CompileRenderAsync(templateKey, model);
                email.Body = new TextPart(TextFormat.Html) { Text = html };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error compilando la plantilla de correo {Template}", templateKey);
                throw;
            }

            if (!int.TryParse(_environmentConfig.EmailPort, out var emailPort))
                throw new InvalidOperationException(
                    $"El puerto de correo '{_environmentConfig.EmailPort}' no es un número válido.");

            using var smtp = new SmtpClient();
            var emailHost = _environmentConfig.EmailHost;

            await smtp.ConnectAsync(emailHost, emailPort, SecureSocketOptions.StartTls);
            await smtp.AuthenticateAsync(username, password);
            await smtp.SendAsync(email);
            await smtp.DisconnectAsync(true);

            return true;
        }
    }
}