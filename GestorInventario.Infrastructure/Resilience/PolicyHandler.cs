using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Polly;

namespace GestorInventario.Infrastructure.Resilience
{
    public class PolicyHandler
    {
        private readonly ILogger<PolicyHandler> _logger;

        public PolicyHandler(ILogger<PolicyHandler> logger)
        {
            _logger = logger;
        }
        private static PolicyBuilder BuildSqlAndHttpExceptions() =>
        Policy.Handle<SqlException>()
          .Or<DbUpdateException>()
          .Or<TimeoutException>()
          .Or<HttpRequestException>();
        public IAsyncPolicy<T> GetCombinedPolicyAsync<T>()
        {
            var retryPolicy = BuildSqlAndHttpExceptions()
                .WaitAndRetryAsync(
                    retryCount: 5,
                    sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                    onRetry: (exception, calculatedWaitDuration, attempt, context) =>
                    {
                        _logger.LogWarning(exception, "Reintento {Attempt}/5 en {Delay} por {ExceptionType}",
                            attempt, calculatedWaitDuration, exception.GetType().Name);
                    });

            var circuitBreakerPolicy = BuildSqlAndHttpExceptions()
                .CircuitBreakerAsync(
                    exceptionsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromSeconds(30),
                    onBreak: (exception, timespan, context) =>
                    {
                        _logger.LogError(exception, "Circuito abierto por {ExceptionType}; duración {BreakDuration}",
                            exception.GetType().Name, timespan);
                    },
                    onReset: (context) =>
                    {
                        _logger.LogInformation("Circuito cerrado. Operaciones normalizadas.");
                    },
                    onHalfOpen: () =>
                    {
                        _logger.LogInformation("Circuito en estado Half-Open: La siguiente llamada será de prueba.");
                    });

            var fallbackPolicy = Policy<T>
                .Handle<Exception>()
                .FallbackAsync(
                    fallbackAction: (context, cancellationToken) =>
                        Task.FromResult(Activator.CreateInstance<T>()),
                    onFallbackAsync: (delegateResult, context) =>
                    {
                        _logger.LogWarning(delegateResult.Exception,
                            "Fallback ejecutado: se devuelve el valor por defecto de {ResultType}",
                            typeof(T).Name);
                        return Task.CompletedTask;
                    });

            var combinedNonGenericPolicy = Policy.WrapAsync(retryPolicy, circuitBreakerPolicy);
            var combinedPolicy = fallbackPolicy.WrapAsync(combinedNonGenericPolicy);
            return combinedPolicy;
        }

     

        public Policy<T> GetCombinedPolicy<T>()
        {
            var retryPolicy = BuildSqlAndHttpExceptions()
                .WaitAndRetry(
                    retryCount: 5,
                    sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                    onRetry: (exception, calculatedWaitDuration, attempt, context) =>
                    {
                        _logger.LogWarning(exception, "Reintento {Attempt}/5 en {Delay} por {ExceptionType}",
                            attempt, calculatedWaitDuration, exception.GetType().Name);
                    });

            var circuitBreakerPolicy = BuildSqlAndHttpExceptions()
                .CircuitBreaker(
                    exceptionsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromSeconds(30),
                    onBreak: (exception, timespan) =>
                    {
                        _logger.LogError(exception, "Circuito abierto por {ExceptionType}; duración {BreakDuration}",
                            exception.GetType().Name, timespan);
                    },
                    onReset: () =>
                    {
                        _logger.LogInformation("Circuito cerrado. Operaciones normalizadas.");
                    },
                    onHalfOpen: () =>
                    {
                        _logger.LogInformation("Circuito en estado Half-Open: La siguiente llamada será de prueba.");
                    });

            var fallbackPolicy = Policy<T>
                .Handle<Exception>()
                .Fallback(
                    fallbackAction: context => Activator.CreateInstance<T>(),
                    onFallback: (delegateResult, context) =>
                        _logger.LogWarning(delegateResult.Exception,
                            "Fallback ejecutado: se devuelve el valor por defecto de {ResultType}",
                            typeof(T).Name));

            var combinedNonGenericPolicy = Policy.Wrap(retryPolicy, circuitBreakerPolicy);
            var combinedPolicy = fallbackPolicy.Wrap(combinedNonGenericPolicy);
            return combinedPolicy;
        }
    }
}