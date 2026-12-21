namespace GestorInventario.Application.Interfaces.Web
{
    public interface IGestorArchivos
    {
      
        Task BorrarArchivoAsync(string ruta, string carpeta);
        Task<string> GuardarArchivoAsync(byte[] contenido, string extension, string carpeta);
    }
}
