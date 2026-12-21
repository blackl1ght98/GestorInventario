using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Shared.Utilities;
using Microsoft.AspNetCore.Hosting;

namespace GestorInventario.Infrastructure.Services
{
    public class GestorArchivosService : IGestorArchivos
    {
        private readonly IWebHostEnvironment _env; // Para poder localizar wwwroot
       

        public GestorArchivosService(IWebHostEnvironment env)
        {
            _env = env;
          
        }

        public Task BorrarArchivoAsync(string ruta, string carpeta)
        {
            if (ruta != null)
            {
                var nombreArchivo = Path.GetFileName(ruta);
                string directorioArchivo = FilePathLocator.Combine(_env.WebRootPath, carpeta, nombreArchivo);

                if (File.Exists(directorioArchivo))
                {
                    File.Delete(directorioArchivo);
                }
            }

            return Task.FromResult(0);
        }



        public async Task<string> GuardarArchivoAsync(byte[] contenido, string extension, string carpeta)
        {
            var nombreArchivo = $"{Guid.NewGuid()}{extension}";

            string folder = FilePathLocator.Combine(_env.WebRootPath, carpeta);

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string rutaFisica = FilePathLocator.Combine(folder, nombreArchivo);

            await File.WriteAllBytesAsync(rutaFisica, contenido);

            
            return Path.Combine(carpeta, nombreArchivo).Replace("\\", "/");
        }
    }
}
