using System.Net;
using GestorInventario.Infrastructure.Paypal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Paypal;

public class PayPalHttpClientTests
{
    private const string TokenOk = "{\"access_token\":\"token-test\"}";
    private const string TokenOkConExpiry = "{\"access_token\":\"token-test\",\"expires_in\":32400}";

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _respuestas;

        public StubHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] respuestas)
            => _respuestas = new Queue<Func<HttpRequestMessage, HttpResponseMessage>>(respuestas);

        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Llamadas++;
            if (_respuestas.Count == 0)
                throw new InvalidOperationException("No quedan respuestas configuradas en el stub.");
            return Task.FromResult(_respuestas.Dequeue()(request));
        }
    }

    private static HttpResponseMessage Respuesta(HttpStatusCode codigo, string cuerpo)
        => new(codigo) { Content = new StringContent(cuerpo) };

    private static PayPalHttpClient CrearSut(StubHandler handler)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Paypal:ClientId"] = "cliente-test",
                ["Paypal:ClientSecret"] = "secreto-test"
            })
            .Build();

        return new PayPalHttpClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://api.paypal.test/") },
            configuracion,
            new Mock<ILogger<PayPalHttpClient>>().Object,
            new PayPalTokenCache());
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_Exito_DevuelveCuerpoSinLanzarExcepciones()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => Respuesta(HttpStatusCode.OK, "{\"id\":\"ORD-1\"}"));
        var sut = CrearSut(handler);

        var resultado = await sut.ExecutePayPalRequestAsync<string>(
            HttpMethod.Get, "v2/checkout/orders/ORD-1");

        Assert.True(resultado.Success);
        Assert.Equal("{\"id\":\"ORD-1\"}", resultado.Unwrap());
        Assert.Equal(2, handler.Llamadas);
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_ErrorHttp_DevuelveFailConMensajePersonalizado()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => Respuesta(HttpStatusCode.BadRequest, "{\"name\":\"PRICING_SCHEME_INVALID_AMOUNT\"}"));
        var sut = CrearSut(handler);

        var resultado = await sut.ExecutePayPalRequestAsync<string>(
            HttpMethod.Post,
            "v1/billing/plans/1/update-pricing-schemes",
            describeError: (status, body) => $"Error al actualizar precios: {status} - {body}");

        Assert.False(resultado.Success);
        Assert.Equal(
            "Error al actualizar precios: 400 - {\"name\":\"PRICING_SCHEME_INVALID_AMOUNT\"}",
            resultado.Message);
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_ErrorHttpSinDescribeError_UsaMensajePorDefecto()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => Respuesta(HttpStatusCode.InternalServerError, "fallo"));
        var sut = CrearSut(handler);

        var resultado = await sut.ExecutePayPalRequestAsync<string>(
            HttpMethod.Get, "v1/billing/plans");

        Assert.False(resultado.Success);
        Assert.Equal("PayPal error 500: fallo", resultado.Message);
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_TokenInvalido_DevuelveFailYNoLlamaAlEndpoint()
    {
        var handler = new StubHandler(_ => Respuesta(HttpStatusCode.Unauthorized, "token caducado"));
        var sut = CrearSut(handler);

        var resultado = await sut.ExecutePayPalRequestAsync<string>(
            HttpMethod.Get, "v1/billing/plans");

        Assert.False(resultado.Success);
        Assert.Contains("Error al obtener el token de PayPal", resultado.Message);
        Assert.Equal(1, handler.Llamadas);
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_ExcepcionDeRed_DevuelveFail()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => throw new HttpRequestException("sin red"));
        var sut = CrearSut(handler);

        var resultado = await sut.ExecutePayPalRequestAsync<string>(
            HttpMethod.Get, "v1/billing/plans");

        Assert.False(resultado.Success);
        Assert.Equal("Error inesperado: sin red", resultado.Message);
    }

    [Fact]
    public async Task GetAccessTokenAsync_RespuestaSinToken_DevuelveFail()
    {
        var handler = new StubHandler(_ => Respuesta(HttpStatusCode.OK, "{}"));
        var sut = CrearSut(handler);

        var resultado = await sut.GetAccessTokenAsync("cliente", "secreto");

        Assert.False(resultado.Success);
        Assert.Equal("No se pudo obtener el token de acceso.", resultado.Message);
    }

    [Fact]
    public async Task GetAccessTokenAsync_Exito_DevuelveToken()
    {
        var handler = new StubHandler(_ => Respuesta(HttpStatusCode.OK, TokenOk));
        var sut = CrearSut(handler);

        var resultado = await sut.GetAccessTokenAsync("cliente", "secreto");

        Assert.True(resultado.Success);
        Assert.Equal("token-test", resultado.Unwrap());
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_TokenVigenteEnCache_NoRepitePeticiónDeToken()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOkConExpiry),
            _ => Respuesta(HttpStatusCode.OK, "{\"id\":\"ORD-1\"}"),
            _ => Respuesta(HttpStatusCode.OK, "{\"id\":\"ORD-2\"}"));
        var sut = CrearSut(handler);

        var primera = await sut.ExecutePayPalRequestAsync<string>(HttpMethod.Get, "v2/checkout/orders/ORD-1");
        var segunda = await sut.ExecutePayPalRequestAsync<string>(HttpMethod.Get, "v2/checkout/orders/ORD-2");

        Assert.True(primera.Success);
        Assert.True(segunda.Success);
        // 1 token + 2 endpoints: la segunda petición reutilizó el token cacheado.
        Assert.Equal(3, handler.Llamadas);
    }

    [Fact]
    public async Task ExecutePayPalRequestAsync_SinExpiresIn_NoCacheaElToken()
    {
        var handler = new StubHandler(
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => Respuesta(HttpStatusCode.OK, "{\"id\":\"ORD-1\"}"),
            _ => Respuesta(HttpStatusCode.OK, TokenOk),
            _ => Respuesta(HttpStatusCode.OK, "{\"id\":\"ORD-2\"}"));
        var sut = CrearSut(handler);

        var primera = await sut.ExecutePayPalRequestAsync<string>(HttpMethod.Get, "v2/checkout/orders/ORD-1");
        var segunda = await sut.ExecutePayPalRequestAsync<string>(HttpMethod.Get, "v2/checkout/orders/ORD-2");

        Assert.True(primera.Success);
        Assert.True(segunda.Success);
        // Sin expires_in no hay datos de validez: token nuevo en cada petición (4 llamadas).
        Assert.Equal(4, handler.Llamadas);
    }
}
