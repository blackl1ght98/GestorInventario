using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Domain.enums.Productos;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IBarCodeService
    {
        Task<OperationResult<BarcodeResultDto>> GenerateUniqueBarCodeAsync(
            BarcodeType type, string data, bool generateImage);
    }
}
