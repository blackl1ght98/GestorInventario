using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;

namespace GestorInventario.Application.Services.Files
{
    public class BarCodeImageStorage : IBarCodeImageStorage
    {
        private readonly IGestorArchivos _gestor;

        public BarCodeImageStorage(IGestorArchivos gestor)
        {
            _gestor = gestor;
        }
        public async Task<string> SaveAsync(byte[] bytes, string extension, string folder)
       => await _gestor.GuardarArchivoAsync(bytes, extension, folder);
    }
}
