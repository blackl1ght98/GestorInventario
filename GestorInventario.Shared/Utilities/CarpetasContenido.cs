namespace GestorInventario.Shared.Utilities;

/// <summary>
/// Nombres de las carpetas bajo wwwroot. Centralizados para que el servicio
/// que guarda imágenes, el middleware que las sirve y las pruebas usen
/// exactamente el mismo valor.
/// </summary>
public static class CarpetasContenido
{
    public const string Imagenes = "imagenes";
    public const string Barcodes = "barcodes";
}
