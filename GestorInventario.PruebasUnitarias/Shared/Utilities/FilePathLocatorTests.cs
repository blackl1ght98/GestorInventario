using GestorInventario.Shared.Utilities;
using Xunit;

namespace GestorInventario.PruebasUnitarias.Shared.Utilities;

public class FilePathLocatorTests : IDisposable
{
    private readonly string _raiz;

    public FilePathLocatorTests()
    {
        _raiz = Path.Combine(Path.GetTempPath(), $"filepath-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_raiz);
    }

    public void Dispose()
    {
        if (Directory.Exists(_raiz))
            Directory.Delete(_raiz, recursive: true);
    }

    private string CrearCarpeta(string nombre, params string[] archivos)
    {
        var carpeta = Path.Combine(_raiz, nombre);
        Directory.CreateDirectory(carpeta);
        foreach (var archivo in archivos)
            File.WriteAllText(Path.Combine(carpeta, archivo), "contenido");
        return carpeta;
    }

    [Fact]
    public void HasFiles_CarpetaConTodasLasPlantillas_DevuelveTrue()
    {
        var carpeta = CrearCarpeta("plantillas", "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        Assert.True(FilePathLocator.HasFiles(carpeta, "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml"));
    }

    [Fact]
    public void HasFiles_FaltaUnaPlantilla_DevuelveFalse()
    {
        var carpeta = CrearCarpeta("plantillas", "ViewOtpCode.cshtml");

        Assert.False(FilePathLocator.HasFiles(carpeta, "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml"));
    }

    [Fact]
    public void FindDirectoryContainingFiles_CarpetaIncompleta_DevuelveNull()
    {
        CrearCarpeta(" ViewsEmailService", "ViewOtpCode.cshtml");

        var resultado = FilePathLocator.FindDirectoryContainingFiles(
            _raiz, "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        Assert.Null(resultado);
    }

    [Fact]
    public void FindDirectoryContainingFiles_CarpetaRenombrada_DevuelveRuta()
    {
        var esperada = CrearCarpeta("PlantillasDeCorreo", "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        var resultado = FilePathLocator.FindDirectoryContainingFiles(
            _raiz, "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        Assert.Equal(esperada, resultado);
    }

    [Fact]
    public void RequireDirectoryContainingFiles_RutaPreferidaCompleta_DevuelvePreferida()
    {
        var preferida = CrearCarpeta("ruta", "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        var resultado = FilePathLocator.RequireDirectoryContainingFiles(
            preferida,
            new[] { _raiz },
            "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        Assert.Equal(preferida, resultado);
    }

    [Fact]
    public void RequireDirectoryContainingFiles_RutaPreferidaIncompleta_BuscaPorContenido()
    {
        CrearCarpeta("ruta", "ViewOtpCode.cshtml");
        var renombrada = CrearCarpeta("otro-nombre", "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        var resultado = FilePathLocator.RequireDirectoryContainingFiles(
            Path.Combine(_raiz, "ruta"),
            new[] { _raiz },
            "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml");

        Assert.Equal(renombrada, resultado);
    }

    [Fact]
    public void RequireDirectoryContainingFiles_SinNingunaCarpeta_LanzaConMensajeClaro()
    {
        CrearCarpeta("ruta", "ViewOtpCode.cshtml");

        var ex = Assert.Throws<DirectoryNotFoundException>(() =>
            FilePathLocator.RequireDirectoryContainingFiles(
                Path.Combine(_raiz, "ruta"),
                new[] { _raiz },
                "ViewOtpCode.cshtml", "ViewRegisterEmail.cshtml"));

        Assert.Contains("ViewRegisterEmail.cshtml", ex.Message);
        Assert.Contains(_raiz, ex.Message);
    }
}
