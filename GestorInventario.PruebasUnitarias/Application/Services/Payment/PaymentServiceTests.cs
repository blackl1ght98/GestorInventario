using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Paypal;
using GestorInventario.Application.DTOS.Paypal.Orders;
using GestorInventario.Application.DTOS.Paypal.Refunds;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Payment;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.enums.Pedido;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Payment;

public class PaymentServiceTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPedidoRepository> _orders = new();
    private readonly Mock<IPaypalRepository> _paypal = new();
    private readonly Mock<IPaypalOrderService> _paypalOrder = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly Mock<ICurrentUserAccessor> _currentUser = new();
    private readonly Mock<IUrlService> _url = new();
    private readonly Mock<ILogger<PaymentService>> _logger = new();
    private readonly PaymentService _sut;

    public PaymentServiceTests()
    {
        _uow.SetupGet(u => u.UserRepository).Returns(_users.Object);
        _uow.SetupGet(u => u.PedidoRepository).Returns(_orders.Object);
        _uow.SetupGet(u => u.PaypalRepository).Returns(_paypal.Object);

        _sut = new PaymentService(
            _currentUser.Object, _logger.Object, _uow.Object, _paypalOrder.Object,
            _email.Object, _paypal.Object, _url.Object);
    }

    private static RefundFormDto Refund() => new()
    {
        NumeroPedido = "PED-1",
        NombreCliente = "Cliente",
        EmailCliente = "cliente@test.com",
        MotivoRembolso = "Prueba"
    };

    [Fact]
    public async Task ReintentarPago_PedidoCancelado_DevuelveMensajeEspecifico()
    {
        _orders.Setup(r => r.ObtenerPedidoPorIdAsync(10)).ReturnsAsync(new Pedidos
        {
            Id = 10,
            EstadoPedido = EstadoPedido.Cancelado.ToString(),
            NumeroPedido = "PED-10"
        });

        var resultado = await _sut.ReintentarPagoAsync(10);

        Assert.False(resultado.Success);
        Assert.Equal("No puedes pagar un pedido ya cancelado", resultado.Message);
    }

    [Fact]
    public async Task ProcesarRembolso_ConItems_RegistraYEnviaEmail()
    {
        var detalles = new PayPalOrderDetailsDto
        {
            OrderId = "pay-1",
            Intent = "CAPTURE",
            Status = "COMPLETED",
            Items = new List<PayPalItemDto>
            {
                new() { Name = "Producto", Sku = "SKU-1", UnitAmount = 10m, Currency = "EUR" }
            },
            Captures = new List<PayPalCaptureDto>
            {
                new() { CaptureId = "cap-1", Status = "COMPLETED", Amount = 20.70m, Currency = "EUR" }
            },
            Refunds = new List<PayPalRefundDto>
            {
                new()
                {
                    RefundId = "refund-1",
                    Status = "COMPLETED",
                    Amount = 10m,
                    Currency = "EUR",
                    InvoiceId = "inv-1"
                }
            }
        };
        LogRembolso? guardado = null;
        _paypal.Setup(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()))
            .Callback<LogRembolso>(r => guardado = r)
            .ReturnsAsync(OperationResult<LogRembolso>.Ok(new LogRembolso()));
        _email.Setup(e => e.EnviarEmailSolicitudRembolsoAsync(It.IsAny<EmailReembolsoAprobadoDto>()))
            .ReturnsAsync(OperationResult<string>.Ok("Enviado"));

        var resultado = await _sut.ProcesarRembolsoAsync(detalles, 1, Refund(), 10, "cliente@test.com");

        Assert.True(resultado.Success);
        _paypal.Verify(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()), Times.Once);
        _email.Verify(e => e.EnviarEmailSolicitudRembolsoAsync(It.IsAny<EmailReembolsoAprobadoDto>()), Times.Once);

        // El importe de la solicitud no debe quedar a 0: cobrado (20.70) - ya reembolsado (10).
        Assert.NotNull(guardado);
        Assert.Equal(10.70m, guardado!.MontoRembolsado);
        Assert.Equal(EstadoRembolso.EnRevision.ToString(), guardado.EstadoRembolso);
    }

    [Fact]
    public async Task ProcesarRembolso_SinItems_DevuelveFailSinRegistrar()
    {
        var detalles = new PayPalOrderDetailsDto
        {
            OrderId = "pay-1",
            Intent = "CAPTURE",
            Status = "COMPLETED",
            Items = new List<PayPalItemDto>()
        };

        var resultado = await _sut.ProcesarRembolsoAsync(detalles, 1, Refund(), 10, "cliente@test.com");

        Assert.False(resultado.Success);
        Assert.Equal("No se puede procesar el rembolso sin productos asociados", resultado.Message);
        _paypal.Verify(r => r.AgregarRembolsoAsync(It.IsAny<LogRembolso>()), Times.Never);
        _email.Verify(e => e.EnviarEmailSolicitudRembolsoAsync(It.IsAny<EmailReembolsoAprobadoDto>()), Times.Never);
    }
}