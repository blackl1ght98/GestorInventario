using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IImageOptimizerService
    {
        Task<Stream> ProcessImageOnDemandAsync(string imagePath, int? width = null, int? height = null, int quality = 50, bool isLcpCandidate = false);
        Task<string> OptimizeAndSaveImageAsync(
         byte[] imageBytes,
         string originalFileName,
         string folder = CarpetasContenido.Imagenes,
         bool isLcpCandidate = false);

    }
}
