using GestorInventario.Middlewares;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Middlewares;

/// <summary>
/// Tests de la lógica de decisión del guard antiforgery (endpoint metadata):
/// valida SOLO los métodos unsafe sin [ValidateAntiForgeryToken] ni
/// [IgnoreAntiforgeryToken]. La regresión del logout (doble validación con
/// endpoints ya protegidos por atributo) nació de un cambio del guard sin
/// cobertura: estos tests son el seguro.
/// </summary>
public class AntiforgeryGuardMiddlewareTests
{
    private static (HttpContext Ctx, Mock<IAntiforgery> Mock, int[] NextCalls) CrearContexto(params object[] metadata)
    {
        var mock = new Mock<IAntiforgery>();
        var services = new ServiceCollection();
        services.AddSingleton(mock.Object);
        var sp = services.BuildServiceProvider();

        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Response.Body = new MemoryStream();

        var endpoint = new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(metadata),
            "test-endpoint");
        ctx.SetEndpoint(endpoint);

        return (ctx, mock, new int[1]);
    }

    private static AntiforgeryGuardMiddleware CrearSut(int[] nextCalls) =>
        new(_ => { nextCalls[0]++; return Task.CompletedTask; },
            NullLogger<AntiforgeryGuardMiddleware>.Instance);

    [Fact]
    public async Task Post_SinAtributo_NiIgnore_ValidaElToken()
    {
        var (ctx, mock, calls) = CrearContexto();
        ctx.Request.Method = HttpMethods.Post;
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        mock.Verify(a => a.ValidateRequestAsync(ctx), Times.Once);
        Assert.Equal(1, calls[0]);
    }

    [Fact]
    public async Task Post_ConValidateAntiForgeryToken_ElGuardNoValida_LoDejaAlAtributo()
    {
        var (ctx, mock, calls) = CrearContexto(new ValidateAntiForgeryTokenAttribute());
        ctx.Request.Method = HttpMethods.Post;
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        mock.Verify(a => a.ValidateRequestAsync(It.IsAny<HttpContext>()), Times.Never);
        Assert.Equal(1, calls[0]);
    }

    [Fact]
    public async Task Post_ConIgnoreAntiforgeryToken_ElGuardNoValida()
    {
        var (ctx, mock, calls) = CrearContexto(new IgnoreAntiforgeryTokenAttribute());
        ctx.Request.Method = HttpMethods.Post;
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        mock.Verify(a => a.ValidateRequestAsync(It.IsAny<HttpContext>()), Times.Never);
        Assert.Equal(1, calls[0]);
    }

    [Theory]
    // Literales en vez de HttpMethods.X: en .NET 11 esos miembros no son
    // constantes de compilación y CS0182 los rechaza dentro de InlineData.
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task MetodosSeguros_NuncaValidan(string metodo)
    {
        var (ctx, mock, calls) = CrearContexto();
        ctx.Request.Method = metodo;
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        mock.Verify(a => a.ValidateRequestAsync(It.IsAny<HttpContext>()), Times.Never);
        Assert.Equal(1, calls[0]);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Mutantes_SinAtributo_Validan(string metodo)
    {
        var (ctx, mock, calls) = CrearContexto();
        ctx.Request.Method = metodo;
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        mock.Verify(a => a.ValidateRequestAsync(ctx), Times.Once);
        Assert.Equal(1, calls[0]);
    }

    [Fact]
    public async Task TokenInvalido_Responde400ConCuerpoExplicativo_YNoEjecutaLaAccion()
    {
        var (ctx, mock, calls) = CrearContexto();
        ctx.Request.Method = HttpMethods.Post;
        mock.Setup(a => a.ValidateRequestAsync(ctx))
            .ThrowsAsync(new AntiforgeryValidationException("token no valido"));
        var sut = CrearSut(calls);

        await sut.InvokeAsync(ctx);

        Assert.Equal(0, calls[0]);
        Assert.Equal(400, ctx.Response.StatusCode);
        ctx.Response.Body.Position = 0;
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        Assert.Contains("expirada", body);
    }
}
