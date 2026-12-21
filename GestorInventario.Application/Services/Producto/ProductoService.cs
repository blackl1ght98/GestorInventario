using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.Mappers;
using GestorInventario.Domain.enums.Productos;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Producto
{
    public class ProductoService : IProductoService
    {
        private readonly IGestorArchivos _gestorArchivos;
        private readonly IBarCodeService _barCodeService;
        private readonly ILogger<ProductoService> _logger;
        private readonly IProductRepository _productRepository;
        private readonly IImageOptimizerService _imageOptimizerService;

        public ProductoService(IGestorArchivos gestorArchivos, IBarCodeService barcode, ILogger<ProductoService> logger,
            IProductRepository product, IImageOptimizerService image)
        {
            _gestorArchivos = gestorArchivos;
            _barCodeService = barcode;
            _logger = logger;
            _productRepository = product;
            _imageOptimizerService = image;
        }

        public async Task<OperationResult<string>> CrearProductoAsync(CrearProductoConImagenDto model)
        {
            // 1/4. Validar el nombre antes de guardar la imagen en disco para no
            // dejar archivos huérfanos si el producto se rechaza por duplicado.
            var existeProducto = await _productRepository
                .ExisteNombreProductoAsync(model.NombreProducto);
            if (existeProducto)
                return OperationResult<string>.Fail(
                    "Ya hay un product con ese nombre, proporcione otro nombre");

            // 2/4. Generar código de barras único.
            var barcodeResult = await _barCodeService.GenerateUniqueBarCodeAsync(
                BarcodeType.EAN_13, "", true);
            if (!barcodeResult.Success)
                return OperationResult<string>.Fail(barcodeResult.Message);

            var barcode = barcodeResult.Unwrap();

            var dto = new DatosProductoDto
            {
                NombreProducto = model.NombreProducto,
                DescripcionProducto = model.Descripcion,
                Imagen = "",
                Cantidad = model.Cantidad,
                Precio = model.Precio,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow,
                IdProveedor = model.IdProveedor,
                CodigoBarras = barcode.Code,
                TipoCodigoBarras = BarcodeType.EAN_13.ToString(),
                CodigoBarrasImagen = barcode.ImagePath,
            };
            var producto = ProductoMapper.CrearProducto(dto);

            // 3/4. Procesar imagen (si vino archivo).
            if (model.ArchivoImagenBytes is { Length: > 0 } &&
                !string.IsNullOrEmpty(model.ArchivoImagenNombre))
            {
                try
                {
                    producto.Imagen = await _imageOptimizerService.OptimizeAndSaveImageAsync(
                        model.ArchivoImagenBytes,
                        model.ArchivoImagenNombre);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Error al procesar la imagen: {FileName}",
                        model.ArchivoImagenNombre);
                    return OperationResult<string>.Fail("Ocurrio un error al procesar la imagen");
                }
            }

            // 4/4. Persistir: propagar el fallo de BD en lugar de devolver éxito falso.
            var resultado = await _productRepository.AgregarProductoAsync(producto);
            if (!resultado.Success)
                return OperationResult<string>.Fail(resultado.Message);

            _logger.LogInformation(
                "Producto creado exitosamente: {NombreProducto}, UpcCode: {UpcCode}",
                producto.NombreProducto, producto.CodigoBarras);

            return OperationResult<string>.Ok("Producto creado  exitosamente");
        }

        public async Task<OperationResult<string>> EditarProductoAsync(EditarProductoDto model, int usuarioId)
        {
            // 1/4. Cargar entidad y capturar la imagen anterior.
            var producto = await _productRepository.ObtenerProductoPorIdAsync(model.Id);
            if (producto is null)
                return OperationResult<string>.Fail();

            string? imagenAnterior = producto.Imagen;
            bool seGeneroNuevaImagen = false;

            // 2/4. Aplicar cambios del DTO mediante el mapper (incluye FechaModificacion).
            ProductoMapper.AplicarCambios(producto, model);

            if (model.ArchivoImagenBytes is { Length: > 0 } &&
                !string.IsNullOrEmpty(model.ArchivoImagenNombre))
            {
                _logger.LogDebug(
                    "Procesando imagen: {FileName}", model.ArchivoImagenNombre);

                try
                {
                    producto.Imagen = await _imageOptimizerService.OptimizeAndSaveImageAsync(
                        model.ArchivoImagenBytes,
                        model.ArchivoImagenNombre,
                        CarpetasContenido.Imagenes);

                    seGeneroNuevaImagen = true;

                    _logger.LogInformation(
                        "Imagen guardada: {ImagenPath}", producto.Imagen);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Error al procesar la imagen: {FileName}",
                        model.ArchivoImagenNombre);
                    return OperationResult<string>.Fail("Ocurrio un error al procesar la imagen");
                }
            }

            // 3/4. Actualizar en BD; propagar fallo antes de borrar archivos.
            var resultado = await _productRepository.ActualizarProductoAsync(producto);
            if (!resultado.Success)
                return OperationResult<string>.Fail(resultado.Message);

            // 4/4. Solo borrar la imagen anterior si la BD confirmó el cambio
            //      y se generó una nueva.
            if (seGeneroNuevaImagen && !string.IsNullOrEmpty(imagenAnterior))
            {
                string fileName = Path.GetFileName(imagenAnterior);
                await _gestorArchivos.BorrarArchivoAsync(fileName, CarpetasContenido.Imagenes);
            }

            _logger.LogInformation(
                "Producto con ID {Id} actualizado por usuario {UsuarioId}",
                model.Id, usuarioId);

            return OperationResult<string>.Ok("Producto editado con éxito");
        }

        public async Task<OperationResult<string>> EliminarProductoAsync(int id)
        {
            // 1/3. Cargar producto y validar que no tenga pedidos asociados.
            var producto = await _productRepository.ObtenerProductoCompletoAsync(id);
            if (producto == null)
                return OperationResult<string>.Fail("No hay productos para eliminar");
            if (producto.DetallePedido.Any())
            {
                return OperationResult<string>.Fail("El producto tiene pedidos asociados");
            }

            // 2/3. Eliminar en BD; propagar fallo antes de borrar archivos.
            var resultado = await _productRepository.EliminarProductoAsync(producto);
            if (!resultado.Success)
                return OperationResult<string>.Fail(resultado.Message);

            // 3/3. Solo borrar archivos si la BD confirmó la eliminación.
            if (!string.IsNullOrEmpty(producto.Imagen) &&
                !string.IsNullOrEmpty(producto.CodigoBarrasImagen))
            {
                string fileName = Path.GetFileName(producto.Imagen);
                string codigoBarras = Path.GetFileName(producto.CodigoBarrasImagen);
                await _gestorArchivos.BorrarArchivoAsync(fileName, CarpetasContenido.Imagenes);
                await _gestorArchivos.BorrarArchivoAsync(codigoBarras, CarpetasContenido.Barcodes);
            }

            _logger.LogInformation("Producto con ID {Id} eliminado correctamente.", id);
            return OperationResult<string>.Ok("Producto eliminado con exito");
        }
    }
}