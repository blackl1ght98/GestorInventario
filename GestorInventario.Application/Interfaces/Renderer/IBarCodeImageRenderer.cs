using GestorInventario.Domain.enums.Productos;

namespace GestorInventario.Application.Interfaces.Renderer
{
    public interface IBarCodeImageRenderer
    {
        Task<byte[]> RenderAsync(string barcode, BarcodeType type);
    }
}
