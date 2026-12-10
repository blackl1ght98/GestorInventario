using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.Notifications.SendNotification.Telegram
{
    public class CallMeBotService : ICallMeBotService
    {
        private readonly HttpClient _httpClient;
        private readonly string _username;
        private readonly ILogger<CallMeBotService> _logger;

        public CallMeBotService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<CallMeBotService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            _username = new EnvironmentConfig(configuration).TelegramUser;
        }

        public async Task<bool> SendWhatsAppNotificationAsync(string message)
        {
            if (string.IsNullOrEmpty(_username))
            {
                throw new Exception("El usuario de CallMeBot no está configurado en appsettings.json");
            }

           
            var encodedMessage = Uri.EscapeDataString(message);

            var url = $"https://api.callmebot.com/text.php?role={_username}&text={encodedMessage}";

            try
            {
            
                var response = await _httpClient.GetAsync(url);

           
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fallo enviando la notificación de Telegram");
                return false;
            }
        }
    }
}
