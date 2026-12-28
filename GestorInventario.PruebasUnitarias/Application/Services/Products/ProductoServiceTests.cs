using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Services.Producto;
using GestorInventario.Domain.enums.Productos;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Application.Services.Products;

/// <summary>
/// Pruebas de decisiones de negocio de ProductoService. Archivos, imágenes y
/// códigos de barras se mockean: solo importa cuándo se crean/borran.
/// </summary>
public class ProductoServiceTests
{
    private readonly Mock<IGestorArchivos> _mockArchivos = new();
    private readonly Mock<IBarCodeService> _mockBarcode = new();
    private readonly Mock<ILogger<ProductoService>> _mockLogger = new();
    private readonly Mock<IProductRepository> _mockRepo = new();
    private readonly Mock<IImageOptimizerService> _mockImageOptimizer = new();
    private readonly ProductoService _sut;

    public ProductoServiceTests()
    {
        _sut = new ProductoService(
            _mockArchivos.Object,
            _mockBarcode.Object,
            _mockLogger.Object,
            _mockRepo.Object,
            _mockImageOptimizer.Object);

        _mockBarcode.Setup(b => b.GenerateUniqueBarCodeAsync(
                It.IsAny<BarcodeType>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(OperationResult<BarcodeResultDto>.Ok(
                new BarcodeResultDto { Code = "ABC123", ImagePath = "/img/bar.png" }));
    }

    private static CrearProductoConImagenDto NuevoDto(string nombre = "NuevoProducto") => new()
    {
        NombreProducto = nombre,
        Descripcion = "descripcion",
        Cantidad = 10,
        Precio = 100
    };

    private static EditarProductoDto NuevoDtoEdicion(int id = 1, string nombre = "ProductoEditado") => new()
    {
        Id = id,
        NombreProducto = nombre,
        Descripcion = "editado",
        Cantidad = 20,
        Precio = 200
    };

    // ------------------------------------------------------------ CrearProducto

    [Fact]
    public async Task CrearProducto_NombreDuplicado_DevuelveFail()
    {
        var dto = NuevoDto("ProductoExistente");
        _mockRepo.Setup(r => r.ExisteNombreProductoAsync("ProductoExistente")).ReturnsAsync(true);

        var resultado = await _sut.CrearProductoAsync(dto);

        Assert.False(resultado.Success);
        Assert.Contains("Ya hay un product con ese nombre", resultado.Message);
        _mockRepo.Verify(r => r.AgregarProductoAsync(It.IsAny<Productos>()), Times.Never);
    }

    [Fact]
    public async Task CrearProducto_CaminoFelizSinImagen_CreaProductoYDevuelveOk()
    {
        var dto = NuevoDto();
        _mockRepo.Setup(r => r.ExisteNombreProductoAsync(dto.NombreProducto)).ReturnsAsync(false);
        _mockRepo.Setup(r => r.AgregarProductoAsync(It.IsAny<Productos>()))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.CrearProductoAsync(dto);

        Assert.True(resultado.Success);
        _mockRepo.Verify(r => r.AgregarProductoAsync(It.Is<Productos>(p =>
            p.NombreProducto == "NuevoProducto" &&
            p.CodigoBarras == "ABC123" &&
            p.Imagen == "")), Times.Once);
        _mockImageOptimizer.Verify(i => i.OptimizeAndSaveImageAsync(
            It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task CrearProducto_ConImagen_ProcesaImagenYLaAsigna()
    {
        var dto = NuevoDto("ProductoConFoto");
        dto.ArchivoImagenBytes = new byte[] { 1, 2, 3 };
        dto.ArchivoImagenNombre = "foto.jpg";

        _mockRepo.Setup(r => r.ExisteNombreProductoAsync(dto.NombreProducto)).ReturnsAsync(false);
        _mockImageOptimizer.Setup(i => i.OptimizeAndSaveImageAsync(
                dto.ArchivoImagenBytes, dto.ArchivoImagenNombre, CarpetasContenido.Imagenes, false))
            .ReturnsAsync("/imagenes/foto_optimizada.jpg");
        _mockRepo.Setup(r => r.AgregarProductoAsync(It.IsAny<Productos>()))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.CrearProductoAsync(dto);

        Assert.True(resultado.Success);
        _mockRepo.Verify(r => r.AgregarProductoAsync(It.Is<Productos>(p =>
            p.Imagen == "/imagenes/foto_optimizada.jpg")), Times.Once);
    }

    // ------------------------------------------------------------ EditarProductoAsync

    [Fact]
    public async Task EditarProducto_ProductoNoExiste_DevuelveFail()
    {
        _mockRepo.Setup(r => r.ObtenerProductoPorIdAsync(99)).ReturnsAsync((Productos)null!);

        var resultado = await _sut.EditarProductoAsync(NuevoDtoEdicion(99), usuarioId: 1);

        Assert.False(resultado.Success);
        _mockRepo.Verify(r => r.ActualizarProductoAsync(It.IsAny<Productos>()), Times.Never);
    }

    [Fact]
    public async Task EditarProducto_SinCambioDeImagen_ActualizaSinTocarArchivos()
    {
        var dto = NuevoDtoEdicion();
        var producto = new Productos
        {
            Id = 1,
            NombreProducto = "ProductoViejo",
            Imagen = "/imagenes/vieja.jpg",
            Cantidad = 10,
            Precio = 100,
            CodigoBarrasImagen = "/barcodes/viejo.png"
        };
        _mockRepo.Setup(r => r.ObtenerProductoPorIdAsync(1)).ReturnsAsync(producto);
        _mockRepo.Setup(r => r.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.EditarProductoAsync(dto, usuarioId: 1);

        Assert.True(resultado.Success);
        Assert.Equal("ProductoEditado", producto.NombreProducto);
        Assert.Equal("/imagenes/vieja.jpg", producto.Imagen);
        _mockImageOptimizer.Verify(i => i.OptimizeAndSaveImageAsync(
            It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task EditarProducto_ConImagenNueva_BorraAnteriorSiBdConfirma()
    {
        var dto = NuevoDtoEdicion();
        dto.ArchivoImagenBytes = new byte[] { 4, 5, 6 };
        dto.ArchivoImagenNombre = "nueva.jpg";

        var producto = new Productos
        {
            Id = 1,
            NombreProducto = "ProductoViejo",
            Imagen = "/imagenes/vieja.jpg",
            CodigoBarrasImagen = "/barcodes/viejo.png"
        };
        _mockRepo.Setup(r => r.ObtenerProductoPorIdAsync(1)).ReturnsAsync(producto);
        _mockImageOptimizer.Setup(i => i.OptimizeAndSaveImageAsync(
                dto.ArchivoImagenBytes, dto.ArchivoImagenNombre, CarpetasContenido.Imagenes, false))
            .ReturnsAsync("/imagenes/nueva_optimizada.jpg");
        _mockRepo.Setup(r => r.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok());

        var resultado = await _sut.EditarProductoAsync(dto, usuarioId: 1);

        Assert.True(resultado.Success);
        Assert.Equal("/imagenes/nueva_optimizada.jpg", producto.Imagen);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync("vieja.jpg", CarpetasContenido.Imagenes), Times.Once);
    }

    [Fact]
    public async Task EditarProducto_BdFalla_NoBorraImagenAnterior()
    {
        var dto = NuevoDtoEdicion();
        dto.ArchivoImagenBytes = new byte[] { 4, 5, 6 };
        dto.ArchivoImagenNombre = "nueva.jpg";

        var producto = new Productos { Id = 1, Imagen = "/imagenes/vieja.jpg" };
        _mockRepo.Setup(r => r.ObtenerProductoPorIdAsync(1)).ReturnsAsync(producto);
        _mockImageOptimizer.Setup(i => i.OptimizeAndSaveImageAsync(
                It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync("/imagenes/nueva.jpg");
        _mockRepo.Setup(r => r.ActualizarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Fail("Error de BD"));

        await _sut.EditarProductoAsync(dto, usuarioId: 1);

        _mockArchivos.Verify(a => a.BorrarArchivoAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    // ------------------------------------------------------------ EliminarProducto

    [Fact]
    public async Task EliminarProducto_ProductoNoExiste_DevuelveFail()
    {
        _mockRepo.Setup(r => r.ObtenerProductoCompletoAsync(99)).ReturnsAsync((Productos)null!);

        var resultado = await _sut.EliminarProductoAsync(99);

        Assert.False(resultado.Success);
        Assert.Equal("No hay productos para eliminar", resultado.Message);
    }

    [Fact]
    public async Task EliminarProducto_ConArchivos_BorraImagenYBarcodeSiBdConfirma()
    {
        var producto = new Productos
        {
            Id = 1,
            NombreProducto = "ProductoAEliminar",
            Imagen = "/imagenes/producto1.jpg",
            CodigoBarrasImagen = "/barcodes/code1.png"
        };
        _mockRepo.Setup(r => r.ObtenerProductoCompletoAsync(1)).ReturnsAsync(producto);
        _mockRepo.Setup(r => r.EliminarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok("Eliminado"));

        var resultado = await _sut.EliminarProductoAsync(1);

        Assert.True(resultado.Success);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync("producto1.jpg", CarpetasContenido.Imagenes), Times.Once);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync("code1.png", "barcodes"), Times.Once);
    }

    [Fact]
    public async Task EliminarProducto_SoloTieneImagen_NoBorraNada()
    {
        var producto = new Productos
        {
            Id = 2,
            Imagen = "/imagenes/producto2.jpg",
            CodigoBarrasImagen = null!
        };
        _mockRepo.Setup(r => r.ObtenerProductoCompletoAsync(2)).ReturnsAsync(producto);
        _mockRepo.Setup(r => r.EliminarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok("Eliminado"));

        var resultado = await _sut.EliminarProductoAsync(2);

        Assert.True(resultado.Success);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task EliminarProducto_SinArchivos_EliminaSinBorrarNada()
    {
        var producto = new Productos
        {
            Id = 3,
            Imagen = null!,
            CodigoBarrasImagen = null!
        };
        _mockRepo.Setup(r => r.ObtenerProductoCompletoAsync(3)).ReturnsAsync(producto);
        _mockRepo.Setup(r => r.EliminarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Ok("Eliminado"));

        var resultado = await _sut.EliminarProductoAsync(3);

        Assert.True(resultado.Success);
        _mockArchivos.Verify(a => a.BorrarArchivoAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task EliminarProducto_BdFalla_NoBorraArchivos()
    {
        var producto = new Productos
        {
            Id = 4,
            Imagen = "/imagenes/producto4.jpg",
            CodigoBarrasImagen = "/barcodes/code4.png"
        };
        _mockRepo.Setup(r => r.ObtenerProductoCompletoAsync(4)).ReturnsAsync(producto);
        _mockRepo.Setup(r => r.EliminarProductoAsync(producto))
            .ReturnsAsync(OperationResult<Productos>.Fail("Error de BD"));

        await _sut.EliminarProductoAsync(4);

        _mockArchivos.Verify(a => a.BorrarArchivoAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
