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

        public async Task<OperationResult<string>> CrearProducto(ProductoDto model)
        {
            var barcodeResult = await _barCodeService.GenerateUniqueBarCodeAsync(
                BarcodeType.EAN_13, "", true);
            if (!barcodeResult.Success)
                return OperationResult<string>.Fail(barcodeResult.Message);

            var barcode = barcodeResult.Unwrap();

            var dto = new CrearProductoDto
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

            var existeProducto = await _productRepository
                .ExisteNombreProductoAsync(producto.NombreProducto);
            if (existeProducto)
                return OperationResult<string>.Fail(
                    "Ya hay un product con ese nombre, proporcione otro nombre");

            await _productRepository.AgregarProductoAsync(producto);
            _logger.LogInformation(
                "Producto creado exitosamente: {NombreProducto}, UpcCode: {UpcCode}",
                producto.NombreProducto, producto.CodigoBarras);

            return OperationResult<string>.Ok("Producto creado  exitosamente");
        }

        public async Task<OperationResult<string>> EditarProducto(EditarProductoDto model, int usuarioId)
        {
            var producto = await _productRepository.ObtenerProductoPorIdAsync(model.Id);
            if (producto is null)
                return OperationResult<string>.Fail();

            producto.NombreProducto = model.NombreProducto;
            producto.FechaModificacion = DateTime.UtcNow;
            producto.Descripcion = model.Descripcion;
            producto.Cantidad = model.Cantidad;
            producto.Precio = model.Precio;
            producto.IdProveedor = model.IdProveedor;

            string? imagenAnterior = producto.Imagen;
            bool seGeneroNuevaImagen = false;

            if (model.ArchivoImagenBytes is { Length: > 0 } &&
                !string.IsNullOrEmpty(model.ArchivoImagenNombre))
            {
                _logger.LogDebug(
                    "Procesando imagen: {FileName}", model.ArchivoImagenNombre);

                try
                {
                    // 1. Primero guarda la nueva imagen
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

            // 2. Actualiza en BD
            var resultado = await _productRepository.ActualizarProductoAsync(producto);

            // 3. Solo borra la imagen antigua si la BD confirmó el cambio
            //    Y se generó una imagen nueva
            if (resultado.Success && seGeneroNuevaImagen && !string.IsNullOrEmpty(imagenAnterior)) // ← NUEVO
            {
                string fileName = Path.GetFileName(imagenAnterior);
                await _gestorArchivos.BorrarArchivo(fileName, CarpetasContenido.Imagenes);
            }

            _logger.LogInformation(
                "Producto con ID {Id} actualizado por usuario {UsuarioId}",
                model.Id, usuarioId);

            return OperationResult<string>.Ok("Producto editado con éxito");
        }

        public async Task<OperationResult<string>> EliminarProducto(int Id)
        {
            var producto = await _productRepository.ObtenerProductoCompletoAsync(Id);
            if (producto == null)
                return OperationResult<string>.Fail("No hay productos para eliminar");
            if (producto.DetallePedido.Any())
            {
                return OperationResult<string>.Fail("El producto tiene pedidos asociados");
            }

            // 1. Elimina en BD primero
            var resultado = await _productRepository.EliminarProductoAsync(producto);

            // 2. Solo borra la imagen si la BD confirmó
            if (resultado.Success && !string.IsNullOrEmpty(producto.Imagen) &&
                !string.IsNullOrEmpty(producto.CodigoBarrasImagen))
            {
                string fileName = Path.GetFileName(producto.Imagen);
                string codigoBarras = Path.GetFileName(producto.CodigoBarrasImagen);
                await _gestorArchivos.BorrarArchivo(fileName, CarpetasContenido.Imagenes);
                await _gestorArchivos.BorrarArchivo(codigoBarras, "barcodes");
            }

            _logger.LogInformation("Producto con ID {Id} eliminado correctamente.", Id);
            return OperationResult<string>.Ok("Producto eliminado con exito");
        }
    }
}