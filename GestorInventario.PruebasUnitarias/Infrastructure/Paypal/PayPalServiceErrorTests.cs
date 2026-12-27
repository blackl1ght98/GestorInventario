using GestorInventario.Infrastructure.Paypal.Subscriptions;
using GestorInventario.Shared.Utilities;

using GestorInventario.Application.Interfaces.Payments;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Paypal;

public class PayPalServiceErrorTests
{
    private sealed class FakePayPalClient : IPayPalHttpClient
    {
        public int Codigo { get; init; } = 400;
        public string Cuerpo { get; init; } = "{\"name\":\"ERROR_DE_PAYPAL\"}";

        private OperationResult<T> Fallo<T>(Func<int, string, string>? describeError) =>
            OperationResult<T>.Fail(describeError?.Invoke(Codigo, Cuerpo) ?? "PayPal error");

        public Task<OperationResult<string>> GetAccessTokenAsync(string clientId, string clientSecret) =>
            Task.FromResult(OperationResult<string>.Ok("token-test", "Token obtenido"));

        public Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object? content = null,
            string? rawJsonBody = null,
            Func<int, string, string>? describeError = null) =>
            Task.FromResult(Fallo<T>(describeError));

        public Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            object content,
            Func<int, string, string>? describeError = null) =>
            Task.FromResult(Fallo<T>(describeError));

        public Task<OperationResult<T>> ExecutePayPalRequestAsync<T>(
            HttpMethod method,
            string endpoint,
            string rawJsonBody,
            Func<int, string, string>? describeError = null) =>
            Task.FromResult(Fallo<T>(describeError));
    }

    private static PaypalSubscriptionService CrearSut(FakePayPalClient paypal) =>
        new(new Mock<ILogger<PaypalSubscriptionService>>().Object, paypal);

    [Fact]
    public async Task CreateProductAsync_PaypalFalla_PropagaMensajeSinLanzarExcepciones()
    {
        var sut = CrearSut(new FakePayPalClient());

        var resultado = await sut.CreateProductAsync("Producto", "Descripción", "SERVICE", "DIGITAL_GOODS");

        Assert.False(resultado.Success);
        Assert.Equal("Error al crear el product 400 - {\"name\":\"ERROR_DE_PAYPAL\"}", resultado.Message);
    }

    [Fact]
    public async Task ObtenerDetallesPlan_PaypalFalla_PropagaMensajeDelDescribeError()
    {
        var sut = CrearSut(new FakePayPalClient { Codigo = 404, Cuerpo = "no existe" });

        var resultado = await sut.ObtenerDetallesPlanAsync("PLAN-1");

        Assert.False(resultado.Success);
        Assert.Equal("Error al obtener los detalles del plan: 404 - no existe", resultado.Message);
    }

    [Fact]
    public async Task Subscribirse_PaypalFalla_PropagaMensajeSinLanzarExcepciones()
    {
        var sut = CrearSut(new FakePayPalClient());

        var resultado = await sut.SubscribirseAsync("PLAN-1", "https://retorno", "https://cancelar", "Plan");

        Assert.False(resultado.Success);
        Assert.Equal("Error al subscribirse: 400 - {\"name\":\"ERROR_DE_PAYPAL\"}", resultado.Message);
    }

    [Fact]
    public async Task DesactivarPlan_PaypalFalla_PropagaMensajeSinLanzarExcepciones()
    {
        var sut = CrearSut(new FakePayPalClient { Codigo = 500, Cuerpo = "fallo interno" });

        var resultado = await sut.DesactivarPlanAsync("PLAN-1");

        Assert.False(resultado.Success);
        Assert.Equal("Error al desactivar el plan: 500- fallo interno", resultado.Message);
    }
}
