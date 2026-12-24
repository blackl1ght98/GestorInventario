using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.Renderer;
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
                {
                    var codigo = await GenerarCodigoUnicoAsync(GenerateUPCACode, "UPC-A");
                    if (!codigo.Success)
                        return OperationResult<BarcodeResultDto>.Fail(codigo.Message);
                    barcode = codigo.Data!;
                    break;
                }
                case BarcodeType.EAN_13:
                {
                    // Los códigos EAN-13 también deben ser únicos en catálogo.
                    var codigo = await GenerarCodigoUnicoAsync(GenerateEAN13Code, "EAN-13");
                    if (!codigo.Success)
                        return OperationResult<BarcodeResultDto>.Fail(codigo.Message);
                    barcode = codigo.Data!;
                    break;
                }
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
                var imagePath = await _storage.SaveAsync(imageBytes, ".png", CarpetasContenido.Barcodes);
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

        /// <summary>
        /// Genera un código hasta que no exista ninguno igual en catálogo,
        /// o falla tras el máximo de intentos.
        /// </summary>
        private async Task<OperationResult<string>> GenerarCodigoUnicoAsync(
            Func<string> generador, string nombreTipo)
        {
            const int maxAttempts = 10;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                string code = generador();
                _logger.LogDebug("Intento {Attempt} - Código {Tipo} generado: {Code}",
                    attempt, nombreTipo, code);

                // Verificar unicidad
                var existe = await _productRepository.ObtenerCodigoUPCAsync(code);
                if (!existe)
                {
                    _logger.LogInformation("Código {Tipo} único generado: {Code}", nombreTipo, code);
                    // Named argument: evita la sobrecarga Ok(string message), que dejaría Data nulo.
                    return OperationResult<string>.Ok( code,"Codigo de barras generado exitosamente");
                }

                _logger.LogWarning("Código {Tipo} {Code} ya existe, generando uno nuevo.", nombreTipo, code);
            }

            _logger.LogError("No se pudo generar un código {Tipo} único tras {MaxAttempts} intentos.",
                nombreTipo, maxAttempts);
            return OperationResult<string>.Fail(
                $"No se pudo generar un código {nombreTipo} único tras {maxAttempts} intentos.");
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