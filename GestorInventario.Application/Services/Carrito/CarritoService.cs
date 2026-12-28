using GestorInventario.Application.DTOS.Carrito;
using GestorInventario.Application.Factories;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.Carrito
{
    public class CarritoService : ICarritoService
    {
        private readonly ICarritoRepository _carritoRepository;
        private readonly ICurrentUserAccessor _currentUserAccessor;
        private readonly ILogger<CarritoService> _logger;
        private readonly IPedidoService _pedidoService;
        private readonly IPedidoRepository _pedidoRepository;
        private readonly IProductRepository _productRepository;

        public CarritoService(ICarritoRepository carritoRepository, IPedidoService pedido, IProductRepository product,
            ICurrentUserAccessor currentUserAccessor, ILogger<CarritoService> logger,
            IPedidoRepository pedidoRepository)
        {
            _carritoRepository = carritoRepository;
            _currentUserAccessor = currentUserAccessor;
            _logger = logger;
            _pedidoService = pedido;
            _pedidoRepository = pedidoRepository;
            _productRepository = product;
        }

        public async Task EliminarCarritoActivoAsync()
        {
            var usuarioId = _currentUserAccessor.GetCurrentUserId();

            if (usuarioId <= 0)
            {
                _logger.LogWarning("Intento de eliminar carrito sin usuario autenticado");
                return;
            }

            try
            {
                // 1. Obtener el carrito activo del usuario (debería ser solo uno)
                var carritoActivo = await _carritoRepository.ObtenerCarritoUsuarioAsync(usuarioId);

                if (carritoActivo == null)
                {
                    _logger.LogDebug("No se encontró carrito activo para el usuario {UsuarioId}", usuarioId);
                    return;
                }

                // 2. Verificar si tiene items
                var items = await _carritoRepository.ObtenerItemsDelCarritoAsync(carritoActivo.Id);

                if (items.Any())
                {
                    _logger.LogInformation("Carrito activo del usuario {UsuarioId} tiene productos → no se elimina",
                        usuarioId);
                    return;
                }

                // 3. Eliminar 
               var eliminar=  await _pedidoService.EliminarPedidoAsync(carritoActivo.Id);
               if (!eliminar.Success)
               {
                   return;
               }
                _logger.LogInformation("Carrito activo vacío eliminado para el usuario {UsuarioId}", usuarioId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al intentar eliminar el carrito activo del usuario {UsuarioId}", usuarioId);
            }
        }

        // Método para crear un carrito si no existe
        public async Task<OperationResult<int>> ObtenerOCrearCarritoUsuarioAsync(int userId)
        {
            try
            {
                var carrito = await _carritoRepository.ObtenerCarritoUsuarioAsync(userId);

                if (carrito == null)
                {
                    carrito = PedidosFactory.CrearCarrito(userId);

                    await _pedidoRepository.AgregarPedidoAsync(carrito);
                }

                return OperationResult<int>.Ok(carrito.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ocurrio un error inesperado");
                return OperationResult<int>.Fail("Error al crear el carrito");
            }
        }

        public async Task<OperationResult<string>> IncrementarCantidadAsync(int id)
        {
            // El ítem solo se carga si pertenece al carrito del usuario autenticado (anti-IDOR).
            var detalle = await _carritoRepository.ObtenerItemDelCarritoAsync(
                id, _currentUserAccessor.GetCurrentUserId());

            if (detalle == null)
            {
                _logger.LogWarning("Ítem de carrito {ItemId} no encontrado", id);
                return OperationResult<string>.Fail();
            }

            var producto = await _productRepository.ObtenerProductoPorIdAsync(detalle.ProductoId);
            if (producto == null || producto.Cantidad <= 0)
            {
                return OperationResult<string>.Fail("Inventario insuficiente para el product elegido");
            }

            // 1. Primero actualizamos el stock
            producto.Cantidad--;
            await _productRepository.ActualizarProductoAsync(producto);

            // 2. Luego incrementamos la cantidad en el carrito
            detalle.Cantidad++;
            await _pedidoRepository.ActualizarDetallePedidoAsync(detalle);

            return OperationResult<string>.Ok("IncrementarCantidadAsync realizado con exito");
        }

        public async Task<OperationResult<string>> AgregarProductoAlCarritoAsync(AddProductShopCartDto productoDto)
        {
            if (productoDto.Cantidad <= 0)
            {
                return OperationResult<string>.Fail("La cantidad debe ser mayor a cero.");
            }

            var producto = await _productRepository.ObtenerProductoPorIdAsync(productoDto.IdProducto);
            if (producto == null)
            {
                return OperationResult<string>.Fail();
            }

            if (producto.Cantidad < productoDto.Cantidad)
            {
                return OperationResult<string>.Fail("No hay suficientes productos en stock.");
            }

            var carritoResult = await ObtenerOCrearCarritoUsuarioAsync(productoDto.UsuarioId);
            if (!carritoResult.IsSuccess)
            {
                return OperationResult<string>.Fail("Error al gestionar el carrito");
            }

            var carritoId = carritoResult.Unwrap();
            var detalleExistente = await _productRepository.ObtenerDetallesCarritoAsync(carritoId, productoDto.IdProducto);

            if (detalleExistente != null)
            {
                detalleExistente.Cantidad += productoDto.Cantidad;
                await _pedidoRepository.ActualizarDetallePedidoAsync(detalleExistente);
            }
            else
            {
                var detalle = PedidosFactory.CrearDetalle(carritoId, productoDto.IdProducto, productoDto.Cantidad);
                await _pedidoRepository.AgregarDetallePedidoAsync(detalle);
            }


            producto.Cantidad -= productoDto.Cantidad;
            await _productRepository.ActualizarProductoAsync(producto);

            return OperationResult<string>.Ok("Producto agregado con exito");
        }

        public async Task<OperationResult<string>> DecrementarCantidadAsync(int id)
        {
            // El ítem solo se carga si pertenece al carrito del usuario autenticado (anti-IDOR).
            var detalle = await _carritoRepository.ObtenerItemDelCarritoAsync(
                id, _currentUserAccessor.GetCurrentUserId());

            if (detalle == null)
            {
                _logger.LogWarning("Ítem de carrito {ItemId} no encontrado", id);
                return OperationResult<string>.Fail();
            }

            var producto = await _productRepository.ObtenerProductoPorIdAsync(detalle.ProductoId);
            if (producto == null)
            {
                return OperationResult<string>.Fail("Error al recuperar el producto para devolver stock");
            }

            // 1. Devolvemos el stock inmediatamente
            producto.Cantidad++;
            await _productRepository.ActualizarProductoAsync(producto);

            // 2. Gestionamos la cantidad del item
            detalle.Cantidad--;
            if (detalle.Cantidad <= 0)
            {
                await _pedidoRepository.EliminarDetallePedidoAsync(detalle);
            }
            else
            {
                await _pedidoRepository.ActualizarDetallePedidoAsync(detalle);
            }

            return OperationResult<string>.Ok("DecrementarCantidadAsync realizado con exito");
        }

        public async Task<OperationResult<string>> EliminarProductoCarritoAsync(int id)
        {
            // Igual que en IncrementarCantidadAsync/DecrementarCantidadAsync: restringido al carrito del usuario (anti-IDOR).
            var detalle = await _carritoRepository.ObtenerItemDelCarritoAsync(
                id, _currentUserAccessor.GetCurrentUserId());
            if (detalle == null)
            {
                return OperationResult<string>.Fail();
            }

            var producto = await _productRepository.ObtenerProductoPorIdAsync(detalle.ProductoId);
            if (producto != null)
            {
                producto.Cantidad += detalle.Cantidad;
                await _productRepository.ActualizarProductoAsync(producto);
            }

            await _pedidoRepository.EliminarDetallePedidoAsync(detalle);

            return OperationResult<string>.Ok("Eliminacion exitosa del producto");
        }
    }
}