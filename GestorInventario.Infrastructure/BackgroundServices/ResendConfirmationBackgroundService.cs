using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Infrastructure.BackgroundServices;

/// <summary>
/// Servicio en segundo plano que reenvía automáticamente el enlace de confirmación
/// a usuarios registrados que aún no han verificado su correo.
///
/// Reglas de negocio para evitar abuso:
/// - Máximo 1 reenvío por usuario cada 24 horas.
/// - Máximo 5 reenvíos totales por usuario (registrados en caché con TTL de 30 días).
/// - Solo se reenvía si el enlace anterior ya expiró o no existe.
/// </summary>
public class ResendConfirmationBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ResendConfirmationBackgroundService> _logger;
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(6);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);

    public ResendConfirmationBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<ResendConfirmationBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "ResendConfirmationBackgroundService iniciado. Intervalo: {Intervalo}. Delay inicial: {Delay}",
            Intervalo, StartupDelay);

        await Task.Delay(StartupDelay, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();

                var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
                var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
                var cache = scope.ServiceProvider.GetRequiredService<IHybridCacheService>();

                var usuarios = await userRepository.ObtenerUsuariosAsync();
                var pendientes = usuarios.Where(u => !u.ConfirmacionEmail).ToList();

                _logger.LogInformation(
                    "ResendConfirmationBackgroundService: {Count} usuarios sin confirmar encontrados.",
                    pendientes.Count);

                foreach (var usuario in pendientes)
                {
                    try
                    {
                        // Si el enlace aún no ha expirado, no reenviamos.
                        if (usuario.EmailVerificationTokenExpiry.HasValue &&
                            usuario.EmailVerificationTokenExpiry.Value > DateTime.UtcNow)
                            continue;

                        // No reenviar si ya se envió uno en las últimas 24 horas.
                        var reenvioKey = $"ResendConfirm_BG_{usuario.Id}";
                        var ultimoReenvioStr = await cache.GetStringAsync(reenvioKey);
                        if (!string.IsNullOrEmpty(ultimoReenvioStr) &&
                            DateTime.TryParse(ultimoReenvioStr, out var ultimoReenvio))
                        {
                            if (DateTime.UtcNow - ultimoReenvio < EsperaEntreReenvíos)
                                continue;
                        }

                        // Límite total de reenvíos por usuario.
                        var totalKey = $"ResendConfirm_Total_{usuario.Id}";
                        var totalStr = await cache.GetStringAsync(totalKey);
                        var totalCount = !string.IsNullOrEmpty(totalStr) && int.TryParse(totalStr, out var parsed)
                            ? parsed
                            : 0;

                        if (totalCount >= MaxReenvíosTotales)
                            continue;

                        // Enviar nuevo enlace de confirmación.
                        var resultado = await emailService.SendEmailAsyncRegister(
                            new EmailDto { ToEmail = usuario.Email }, usuario.Id);

                        if (resultado.Success)
                        {
                            await cache.SetStringAsync(
                                reenvioKey, DateTime.UtcNow.ToString("o"), TimeSpan.FromDays(7));
                            await cache.SetStringAsync(
                                totalKey, (totalCount + 1).ToString(), TimeSpan.FromDays(30));

                            _logger.LogInformation(
                                "Reenvío de confirmación enviado a usuario {UserId}: {Email}",
                                usuario.Id, usuario.Email);
                        }
                        else
                        {
                            _logger.LogWarning(
                                "No se pudo reenviar confirmación a usuario {UserId}: {Reason}",
                                usuario.Id, resultado.Message);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            "Error reenviando confirmación a usuario {UserId}", usuario.Id);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("ResendConfirmationBackgroundService cancelado.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error crítico en ResendConfirmationBackgroundService.");
            }

            _logger.LogInformation("Próxima verificación de reenvíos en {Intervalo}", Intervalo);
            await Task.Delay(Intervalo, stoppingToken);
        }

        _logger.LogInformation("ResendConfirmationBackgroundService detenido.");
    }

    private static readonly TimeSpan EsperaEntreReenvíos = TimeSpan.FromHours(24);
    private static readonly int MaxReenvíosTotales = 5;
}
