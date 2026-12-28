using GestorInventario.Application.Interfaces.Renderer;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Services.BarcodeService;
using GestorInventario.Domain.enums.Productos;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.BarcodeService;

public class BarCodeServiceTests
{
    private readonly Mock<IProductRepository> _mockProducto = new();
    private readonly Mock<IBarCodeImageRenderer> _mockRenderer = new();
    private readonly Mock<IBarCodeImageStorage> _mockStorage = new();
    private readonly Mock<ILogger<BarCodeService>> _mockLogger = new();
    private readonly BarCodeService _sut;

    public BarCodeServiceTests()
    {
        _sut = new BarCodeService(
            _mockProducto.Object,
            _mockLogger.Object,
            _mockRenderer.Object,
            _mockStorage.Object);
    }

    [Fact]
    public async Task GenerateUniqueBarCodeAsync_EAN13ConImagen_DevuelveOk()
    {
        _mockRenderer.Setup(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<BarcodeType>()))
            .ReturnsAsync(new byte[] { 1, 2, 3 });
        _mockStorage.Setup(s => s.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync("/images/barcodes/abc.png");

        var resultado = await _sut.GenerateUniqueBarCodeAsync(BarcodeType.EAN_13, "", true);

        Assert.True(resultado.Success, resultado.Message);
        Assert.Equal(13, resultado.Data!.Code.Length);
        Assert.Equal("/images/barcodes/abc.png", resultado.Data.ImagePath);
        // El EAN-13 también se comprueba contra catálogo (unicidad).
        _mockProducto.Verify(p => p.ObtenerCodigoUPCAsync(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GenerateUniqueBarCodeAsync_SinImagen_DevuelveOkConPathVacio()
    {
        var resultado = await _sut.GenerateUniqueBarCodeAsync(BarcodeType.CODE_128, "ABC", false);

        Assert.True(resultado.Success);
        Assert.Equal("ABC", resultado.Data!.Code);
        Assert.Equal(string.Empty, resultado.Data.ImagePath);
        _mockRenderer.Verify(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<BarcodeType>()), Times.Never);
        _mockStorage.Verify(s => s.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GenerateUniqueBarCodeAsync_TipoNoSoportado_DevuelveFail()
    {
        var resultado = await _sut.GenerateUniqueBarCodeAsync((BarcodeType)999, "", true);

        Assert.False(resultado.Success);
        Assert.Equal("Tipo de código de barras no soportado.", resultado.Message);
        _mockRenderer.Verify(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<BarcodeType>()), Times.Never);
    }

    [Fact]
    public async Task GenerateUniqueBarCodeAsync_UPCAAgotado_DevuelveFail()
    {
        _mockProducto.Setup(p => p.ObtenerCodigoUPCAsync(It.IsAny<string>())).ReturnsAsync(true);

        var resultado = await _sut.GenerateUniqueBarCodeAsync(BarcodeType.UPC_A, "", true);

        Assert.False(resultado.Success);
        Assert.Equal("No se pudo generar un código UPC-A único tras 10 intentos.", resultado.Message);
        _mockRenderer.Verify(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<BarcodeType>()), Times.Never);
    }

    [Fact]
    public async Task GenerateUniqueBarCodeAsync_FalloAlRenderizar_DevuelveFail()
    {
        _mockRenderer.Setup(r => r.RenderAsync(It.IsAny<string>(), It.IsAny<BarcodeType>()))
            .ThrowsAsync(new InvalidOperationException("Sin memoria"));

        var resultado = await _sut.GenerateUniqueBarCodeAsync(BarcodeType.EAN_13, "", true);

        Assert.False(resultado.Success);
        Assert.Equal("No se pudo generar la imagen del código de barras.", resultado.Message);
        _mockStorage.Verify(s => s.SaveAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
