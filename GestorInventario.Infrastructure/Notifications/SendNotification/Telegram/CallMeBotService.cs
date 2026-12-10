using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace GestorInventario.Infrastructure.Notifications.SendNotification.Telegram
{
    public class CallMeBotService : ICallMeBotService
    {
        private readonly HttpClient _httpClient;
        private readonly string _username;
        private readonly EnvironmentConfig _environmentConfig;

        public CallMeBotService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
           
            _environmentConfig = new EnvironmentConfig(configuration);
            _username = _environmentConfig.TelegramUser;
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
                Console.WriteLine($"Error enviando notificación: {ex.Message}");
                return false;
            }
        }
    }
}
