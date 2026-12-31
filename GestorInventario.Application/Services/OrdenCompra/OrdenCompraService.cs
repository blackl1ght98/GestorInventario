using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Domain.Common;
using GestorInventario.Domain.enums.Notification;
using GestorInventario.Domain.enums.OrdenCompra;
using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Logging;

namespace GestorInventario.Application.Services.OrdenCompra
{
    /// <summary>
    /// Núcleo de órdenes de compra a proveedor: creación con numeración
    /// automática (OC-YYYY-NNNN, con índice único como red de seguridad),
    /// cancelación antes de recibir y lectura del detalle. Las líneas se
    /// fijan en la creación; si hay que cambiarlas, se cancela y se recrea.
    ///
    /// Nota de capa: Application no referencia EF Core, por lo que las
    /// violaciones de integridad (p.ej. NumeroOrden duplicado en una
    /// creación concurrente) llegan del repositorio como OperationResult.Fail;
    /// la numeración MAX+1 se autorepara en el siguiente intento.
    ///
    /// Los totales se calculan con CalculadoraFiscal (IVA 21% sobre el
    /// subtotal de coste, la misma convención que las ventas: el
    /// CostoUnitario es el precio de compra SIN IVA).
    ///
    /// La recepción atómica (RecibirOrdenCompraAsync) actualiza stock y
    /// coste medio ponderado en una sola transacción.
    /// </summary>
    public class OrdenCompraService : IOrdenCompraService
    {
        private const string PrefijoNumero = "OC";
        private const string CurrencyDefault = "EUR";

        private readonly IOrdenCompraRepository _ordenRepository;
        private readonly IProductRepository _productRepository;
        private readonly IProviderRepository _providerRepository;
        private readonly INotificationRepository _notificationRepository;
        private readonly ICurrentUserAccessor _currentUser;
        private readonly ILogger<OrdenCompraService> _logger;

        public OrdenCompraService(
            IOrdenCompraRepository ordenRepository,
            IProductRepository productRepository,
            IProviderRepository providerRepository,
            INotificationRepository notificationRepository,
            ICurrentUserAccessor currentUser,
            ILogger<OrdenCompraService> logger)
        {
            _ordenRepository = ordenRepository;
            _productRepository = productRepository;
            _providerRepository = providerRepository;
            _notificationRepository = notificationRepository;
            _currentUser = currentUser;
            _logger = logger;
        }

        public async Task<OperationResult<OrdenCompraCreadaDto>> CrearOrdenCompraAsync(CrearOrdenCompraDto dto)
        {
            if (dto is null)
                return OperationResult<OrdenCompraCreadaDto>.Fail("Datos de orden de compra nulos.");

            if (dto.Lineas is null || dto.Lineas.Count == 0)
                return OperationResult<OrdenCompraCreadaDto>.Fail("La orden de compra debe tener al menos una linea.");

            if (dto.Lineas.Any(l => l.Cantidad <= 0))
                return OperationResult<OrdenCompraCreadaDto>.Fail("Todas las lineas deben tener una cantidad mayor que cero.");

            if (dto.Lineas.Any(l => l.CostoUnitario <= 0))
                return OperationResult<OrdenCompraCreadaDto>.Fail("Todas las lineas deben tener un coste unitario mayor que cero.");

            var duplicados = dto.Lineas.GroupBy(l => l.IdProducto)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();
            if (duplicados.Count > 0)
                return OperationResult<OrdenCompraCreadaDto>.Fail(
                    $"Hay lineas duplicadas para los productos: {string.Join(", ", duplicados)}.");

            var usuarioCreador = _currentUser.GetCurrentUserId();
            if (usuarioCreador <= 0)
                return OperationResult<OrdenCompraCreadaDto>.Fail("Usuario no autenticado para crear la orden de compra.");

            var proveedor = await _providerRepository.ObtenerProveedorIdAsync(dto.IdProveedor);
            if (proveedor is null)
                return OperationResult<OrdenCompraCreadaDto>.Fail("El proveedor indicado no existe.");

            var ids = dto.Lineas.Select(l => l.IdProducto).Distinct().ToList();
            var productos = await _productRepository.ObtenerProductosPorIdsAsync(ids);
            var faltantes = ids.Except(productos.Select(p => p.Id)).ToList();
            if (faltantes.Count > 0)
                return OperationResult<OrdenCompraCreadaDto>.Fail(
                    $"No existen productos con id: {string.Join(", ", faltantes)}.");

            var totales = CalculadoraFiscal.CalcularTotales(
                dto.Lineas.Select(l => (l.CostoUnitario, l.Cantidad)));

            var orden = new OrdenesCompra
            {
                NumeroOrden = await GenerarNumeroOrdenAsync(),
                IdProveedor = dto.IdProveedor,
                Estado = EstadoOrdenCompra.Pendiente.ToString(),
                FechaOrden = DateTime.Now,
                Currency = string.IsNullOrWhiteSpace(dto.Currency) ? CurrencyDefault : dto.Currency.Trim(),
                Iva = totales.iva,
                Subtotal = totales.subtotalSinIva,
                Total = totales.totalConIva,
                IdUsuarioCreador = usuarioCreador,
                Notas = dto.Notas,
                FechaCreacion = DateTime.Now,
                DetalleOrdenCompra = dto.Lineas.Select(l => new DetalleOrdenCompra
                {
                    IdProducto = l.IdProducto,
                    Cantidad = l.Cantidad,
                    CostoUnitario = l.CostoUnitario,
                    CantidadRecibida = 0,
                    Subtotal = l.Cantidad * l.CostoUnitario
                }).ToList()
            };

            var resultado = await _ordenRepository.AgregarOrdenAsync(orden);
            if (!resultado.Success)
            {
                _logger.LogWarning("No se pudo crear la orden de compra: {Mensaje}", resultado.Message);
                return OperationResult<OrdenCompraCreadaDto>.Fail(resultado.Message);
            }

            await NotificarProveedorAsync(orden);

            return OperationResult<OrdenCompraCreadaDto>.Ok(
                new OrdenCompraCreadaDto { Id = resultado.Data!.Id, NumeroOrden = resultado.Data.NumeroOrden },
                "Orden de compra creada correctamente");
        }

        public async Task<OperationResult<string>> CancelarOrdenAsync(int idOrden)
        {
            var orden = await _ordenRepository.ObtenerOrdenParaModificarAsync(idOrden);
            if (orden is null)
                return OperationResult<string>.Fail("Orden de compra no encontrada.");

            if (orden.Estado == EstadoOrdenCompra.Cancelada.ToString())
                return OperationResult<string>.Fail("La orden de compra ya esta cancelada.");

            if (orden.Estado != EstadoOrdenCompra.Pendiente.ToString())
                return OperationResult<string>.Fail(
                    "Solo se pueden cancelar ordenes en estado Pendiente (ya hay recepciones registradas).");

            orden.Estado = EstadoOrdenCompra.Cancelada.ToString();
            orden.FechaModificacion = DateTime.Now;

            var resultado = await _ordenRepository.ActualizarOrdenAsync(orden);
            return resultado.Success
                ? OperationResult<string>.Ok("Orden de compra cancelada")
                : OperationResult<string>.Fail(resultado.Message);
        }

        public async Task<OperationResult<OrdenCompraDetalleDto>> ObtenerOrdenDetalleAsync(int idOrden)
        {
            var orden = await _ordenRepository.ObtenerOrdenConDetallesAsync(idOrden);
            if (orden is null)
                return OperationResult<OrdenCompraDetalleDto>.Fail("Orden de compra no encontrada.");

            return OperationResult<OrdenCompraDetalleDto>.Ok(MapearDetalle(orden));
        }

        // --- Portal del proveedor  ---

        public async Task<bool> EsProveedorAsync(int idUsuario) =>
            idUsuario > 0 && await _ordenRepository.EsProveedorAsync(idUsuario);

        public async Task<OperationResult<List<OrdenCompraDetalleDto>>> ObtenerOrdenesPortalAsync(int idUsuario, string? estado = null)
        {
            var ordenes = await _ordenRepository.ObtenerOrdenesParaProveedorAsync(idUsuario, estado);
            return OperationResult<List<OrdenCompraDetalleDto>>.Ok(ordenes.Select(MapearDetalle).ToList());
        }

        public async Task<OperationResult<OrdenCompraDetalleDto>> ObtenerDetallePortalAsync(int idOrden, int idUsuario)
        {
            // El repositorio filtra por el usuario de sesion: una orden de
            // otro proveedor no llega a devolverse (anti-IDOR por construccion).
            var orden = await _ordenRepository.ObtenerOrdenParaProveedorAsync(idOrden, idUsuario);
            if (orden is null)
                return OperationResult<OrdenCompraDetalleDto>.Fail(
                    "Orden no encontrada o no pertenece a tus proveedores.");

            return OperationResult<OrdenCompraDetalleDto>.Ok(MapearDetalle(orden));
        }

        // --- Gestión interna --------------------------------------

        /// <summary>
        /// Registra una recepción (posiblemente parcial): el repositorio
        /// persiste en UNA sola transaccion la CantidadRecibida por linea, el
        /// stock del producto (Productos.Cantidad += recibido) y el
        /// CostoPromedio por media ponderada. Reglas de negocio aqui: solo
        /// ordenes Pendiente/ParcialRecibida, lineas que pertenezcan a la
        /// orden y Recepcion acumulada que no exceda lo pedido.
        /// </summary>
        public async Task<OperationResult<OrdenCompraDetalleDto>> RecibirOrdenCompraAsync(int idOrden, List<LineaRecibidaDto> recepciones)
        {
            if (recepciones is null || recepciones.Count == 0)
                return OperationResult<OrdenCompraDetalleDto>.Fail("Debes indicar la cantidad recibida de al menos una linea.");

            var orden = await _ordenRepository.ObtenerOrdenParaModificarAsync(idOrden);
            if (orden is null)
                return OperationResult<OrdenCompraDetalleDto>.Fail("Orden de compra no encontrada.");

            if (orden.Estado == EstadoOrdenCompra.Cancelada.ToString())
                return OperationResult<OrdenCompraDetalleDto>.Fail("No se puede recibir una orden cancelada.");

            if (orden.Estado == EstadoOrdenCompra.Recibida.ToString())
                return OperationResult<OrdenCompraDetalleDto>.Fail("La orden ya esta recibida por completo.");

            var cantidades = new Dictionary<int, int>();
            foreach (var recepcion in recepciones)
            {
                if (recepcion.CantidadRecibida < 0)
                    return OperationResult<OrdenCompraDetalleDto>.Fail("La cantidad recibida no puede ser negativa.");

                var linea = orden.DetalleOrdenCompra.FirstOrDefault(d => d.Id == recepcion.IdLinea);
                if (linea is null)
                    return OperationResult<OrdenCompraDetalleDto>.Fail("Una de las lineas no pertenece a esta orden.");

                if (linea.CantidadRecibida + recepcion.CantidadRecibida > linea.Cantidad)
                    return OperationResult<OrdenCompraDetalleDto>.Fail(
                        $"Una linea excederia lo pedido ({linea.Cantidad} unidades) con lo indicado.");

                cantidades[linea.Id] = recepcion.CantidadRecibida;
            }

            if (cantidades.Values.All(c => c == 0))
                return OperationResult<OrdenCompraDetalleDto>.Fail("Debes indicar una cantidad recibida mayor que cero.");

            // Estado nuevo: completa si TODAS las lineas quedan cubiertas.
            var todoCompleto = orden.DetalleOrdenCompra.All(d =>
                d.CantidadRecibida + (cantidades.TryGetValue(d.Id, out var recibida) ? recibida : 0) >= d.Cantidad);

            orden.Estado = todoCompleto
                ? EstadoOrdenCompra.Recibida.ToString()
                : EstadoOrdenCompra.ParcialRecibida.ToString();
            if (todoCompleto)
                orden.FechaRecepcion = DateTime.Now;

            var resultado = await _ordenRepository.RecibirOrdenAsync(orden, cantidades);
            if (!resultado.Success)
            {
                _logger.LogError("Fallo al registrar la recepcion de la orden {Id}: {Mensaje}", idOrden, resultado.Message);
                return OperationResult<OrdenCompraDetalleDto>.Fail(resultado.Message);
            }

            return OperationResult<OrdenCompraDetalleDto>.Ok(
                MapearDetalle(orden), "Recepcion registrada correctamente");
        }

        public async Task<OperationResult<List<OrdenCompraDetalleDto>>> ObtenerOrdenesCompraAsync(int? idProveedor = null, string? estado = null)
        {
            var ordenes = await _ordenRepository.ObtenerOrdenesAsync(idProveedor, estado);
            return OperationResult<List<OrdenCompraDetalleDto>>.Ok(ordenes.Select(MapearDetalle).ToList());
        }

      

        /// <summary>
        /// Notifica "orden nueva" a los usuarios vinculados al proveedor
        /// (portal modelo A; el badge llega via la tabla Notificacion ya
        /// existente en la app). Fail-open: si la notificacion falla, la orden
        /// NO se pierde — se loguea y la creacion continua.
        /// </summary>
        private async Task NotificarProveedorAsync(OrdenesCompra orden)
        {
            try
            {
                var usuarios = await _ordenRepository.ObtenerUsuariosPorProveedorAsync(orden.IdProveedor);
                foreach (var usuarioId in usuarios)
                {
                    await _notificationRepository.CrearNotificacionAsync(new Notificacion
                    {
                        UsuarioId = usuarioId,
                        Titulo = "Nueva orden de compra",
                        Mensaje = $"La orden {orden.NumeroOrden} (total {orden.Total} {orden.Currency}) está pendiente de recepción.",
                        Tipo = TipoNotificacion.Info.ToString(),
                        Leida = false,
                        FechaCreacion = DateTime.Now
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo notificar la orden {NumeroOrden} al proveedor", orden.NumeroOrden);
            }
        }

        private async Task<string> GenerarNumeroOrdenAsync()
        {
            var prefijo = $"{PrefijoNumero}-{DateTime.Now.Year}-";
            var ultimo = await _ordenRepository.ObtenerUltimoNumeroOrdenAsync(prefijo);

            var siguiente = 1;
            if (!string.IsNullOrWhiteSpace(ultimo)
                && ultimo.Length > prefijo.Length
                && int.TryParse(ultimo[prefijo.Length..], out var parseado)
                && parseado >= siguiente)
            {
                siguiente = parseado + 1;
            }

            return $"{prefijo}{siguiente:D4}";
        }

        private static OrdenCompraDetalleDto MapearDetalle(OrdenesCompra orden) => new()
        {
            Id = orden.Id,
            NumeroOrden = orden.NumeroOrden,
            IdProveedor = orden.IdProveedor,
            NombreProveedor = orden.IdProveedorNavigation?.NombreProveedor ?? string.Empty,
            Estado = orden.Estado,
            FechaOrden = orden.FechaOrden,
            FechaRecepcion = orden.FechaRecepcion,
            Currency = orden.Currency,
            Iva = orden.Iva,
            Subtotal = orden.Subtotal,
            Total = orden.Total,
            IdUsuarioCreador = orden.IdUsuarioCreador,
            Notas = orden.Notas,
            Lineas = orden.DetalleOrdenCompra
                .OrderBy(d => d.Id)
                .Select(d => new LineaOrdenCompraDetalleDto
                {
                    Id = d.Id,
                    IdProducto = d.IdProducto,
                    NombreProducto = d.IdProductoNavigation?.NombreProducto ?? string.Empty,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.CostoUnitario,
                    CantidadRecibida = d.CantidadRecibida,
                    Subtotal = d.Subtotal
                }).ToList()
        };
    }
}
