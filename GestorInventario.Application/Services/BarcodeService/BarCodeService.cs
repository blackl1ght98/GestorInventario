using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.Renderer.Barcode;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Domain.enums.Productos;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.BarcodeService
{
    public class BarCodeService : IBarCodeService
    {
        private readonly IProductRepository _productRepository;
        private readonly ILogger<BarCodeService> _logger;
        private readonly IBarCodeImageRenderer _renderer;
        private readonly IBarCodeImageStorage _storage;

        public BarCodeService(IProductRepository product, ILogger<BarCodeService> logger,
            IBarCodeImageRenderer renderer, IBarCodeImageStorage storage)
        {
            _productRepository = product;
            _logger = logger;
            _renderer = renderer;
            _storage = storage;
        }

        public async Task<OperationResult<BarcodeResultDto>> GenerateUniqueBarCodeAsync(
            BarcodeType type, string data, bool generateImage)
        {
            _logger.LogInformation("Generando código de barras. Tipo: {Type}, Generar imagen: {GenerateImage}",
                type, generateImage);

            string barcode;
            switch (type)
            {
                case BarcodeType.UPC_A:
                    var codigo = await GenerateUniqueUPCACodeAsync();
                    if (!codigo.Success)
                        return OperationResult<BarcodeResultDto>.Fail(codigo.Message);
                    barcode = codigo.Data!;
                    break;
                case BarcodeType.EAN_13:
                    barcode = GenerateEAN13Code();
                    break;
                case BarcodeType.CODE_128:
                    barcode = GenerateCode128(data);
                    break;
                default:
                    return OperationResult<BarcodeResultDto>.Fail("Tipo de código de barras no soportado.");
            }

            if (!generateImage)
                return OperationResult<BarcodeResultDto>.Ok(
                    new BarcodeResultDto { Code = barcode, ImagePath = string.Empty });

            try
            {
                var imageBytes = await _renderer.RenderAsync(barcode, type);
                var imagePath = await _storage.SaveAsync(imageBytes, ".png", "barcodes");
                return OperationResult<BarcodeResultDto>.Ok(
                    new BarcodeResultDto { Code = barcode, ImagePath = imagePath });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al generar la imagen del código de barras {Barcode}", barcode);
                return OperationResult<BarcodeResultDto>.Fail(
                    "No se pudo generar la imagen del código de barras.");
            }
        }

        private async Task<OperationResult<string>> GenerateUniqueUPCACodeAsync()
        {
            const int maxAttempts = 10;
            int attempts = 0;

            while (attempts < maxAttempts)
            {
                string code = GenerateUPCACode();
                _logger.LogDebug("Intento {Attempt} - Código generado: {Code}", attempts + 1, code);

                // Verificar unicidad
                var exists = await _productRepository.ObtenerCodigoUPC(code);
                if (!exists)
                {
                    _logger.LogInformation("Código UPC-A único generado: {Code}", code);
                    return OperationResult<string>.Ok(code);
                }

                _logger.LogWarning("Código UPC-A {Code} ya existe, generando uno nuevo.", code);
                attempts++;
            }

            _logger.LogError("No se pudo generar un código UPC-A único tras {MaxAttempts} intentos.", maxAttempts);
            return OperationResult<string>.Fail(
                $"No se pudo generar un código UPC-A único tras {maxAttempts} intentos.");
        }

        /// <summary>
        /// Genera los dígitos de datos y añade el dígito de control: el número
        /// que falta para que la suma ponderada sea múltiplo de 10.
        /// </summary>
        private static string GenerarCodigoConDigitoControl(int cantidadDigitos, Func<int, int> peso)
        {
            char[] digitos = new char[cantidadDigitos];
            int sumaPonderada = 0;

            for (int i = 0; i < cantidadDigitos; i++)
            {
                int digito = Random.Shared.Next(0, 10);
                digitos[i] = (char)(digito + '0');
                sumaPonderada += digito * peso(i);
            }

            int digitoControl = (10 - sumaPonderada % 10) % 10;
            return new string(digitos) + digitoControl;
        }

        // UPC-A: 11 dígitos de datos; multiplican por 3 las posiciones 1, 3, 5...
        private static string GenerateUPCACode() =>
            GenerarCodigoConDigitoControl(11, i => i % 2 == 0 ? 3 : 1);

        // EAN-13: 12 dígitos de datos; multiplican por 3 las posiciones 2, 4, 6...
        private static string GenerateEAN13Code() =>
            GenerarCodigoConDigitoControl(12, i => i % 2 == 0 ? 1 : 3);

        private string GenerateCode128(string data)
        {
            if (string.IsNullOrEmpty(data))
            {
                data = Guid.NewGuid().ToString();
                _logger.LogInformation("Generado GUID único para Code 128: {Data}", data);
            }

            return data;
        }
    }
}