using System.Net;
using GestorInventario.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Infrastructure.Services;

public class CurrentUserAccessorTests
{
    private static CurrentUserAccessor CrearSut(IPAddress? ip)
    {
        var contexto = new DefaultHttpContext();
        contexto.Connection.RemoteIpAddress = ip;

        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(contexto);

        return new CurrentUserAccessor(accessor.Object);
    }

    [Fact]
    public void GetClientIpAddress_Ipv4_DevuelveLaMismaDireccion()
    {
        Assert.Equal("192.168.1.10", CrearSut(IPAddress.Parse("192.168.1.10")).GetClientIpAddress());
    }

    [Fact]
    public void GetClientIpAddress_Ipv4MapeadoEnIpv6_ConvierteAIpv4()
    {
        Assert.Equal("192.168.1.10", CrearSut(IPAddress.Parse("::ffff:192.168.1.10")).GetClientIpAddress());
    }

    [Fact]
    public void GetClientIpAddress_Ipv6Loopback_DevuelveIpv4Loopback()
    {
        var resultado = CrearSut(IPAddress.IPv6Loopback).GetClientIpAddress();

        Assert.Equal("127.0.0.1", resultado);
        Assert.NotEqual("0.0.0.1", resultado);
        Assert.NotEqual("::1", resultado);
    }

    [Fact]
    public void GetClientIpAddress_Ipv6Real_LoConserva()
    {
        const string ip = "2001:db8::1";

        Assert.Equal(ip, CrearSut(IPAddress.Parse(ip)).GetClientIpAddress());
    }

    [Fact]
    public void GetClientIpAddress_SinRemoteIp_DevuelveVacio()
    {
        Assert.Equal(string.Empty, CrearSut(null).GetClientIpAddress());
    }

    [Fact]
    public void GetClientIpAddress_SinHttpContext_DevuelveVacio()
    {
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns((HttpContext?)null);
        var sut = new CurrentUserAccessor(accessor.Object);

        Assert.Equal(string.Empty, sut.GetClientIpAddress());
    }
}
