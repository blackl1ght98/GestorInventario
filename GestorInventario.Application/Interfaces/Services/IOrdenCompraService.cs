using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Services
{
    /// <summary>
    /// Núcleo de órdenes de compra a proveedor: creación con numeración
    /// automática (OC-YYYY-NNNN), cancelación antes de recibir, recepción
    /// atómica con actualización de stock y costeo ponderado, y lectura
    /// del detalle (zona interna y portal del proveedor).
    /// </summary>
    public interface IOrdenCompraService
    {
        Task<OperationResult<OrdenCompraCreadaDto>> CrearOrdenCompraAsync(CrearOrdenCompraDto dto);

        Task<OperationResult<string>> CancelarOrdenAsync(int idOrden);

        Task<OperationResult<OrdenCompraDetalleDto>> ObtenerOrdenDetalleAsync(int idOrden);

        // --- Portal del proveedor (modelo A: identidad via el vinculo Proveedores.IdUsuario) ---

        Task<bool> EsProveedorAsync(int idUsuario);

        Task<OperationResult<List<OrdenCompraDetalleDto>>> ObtenerOrdenesPortalAsync(int idUsuario, string? estado = null);

        Task<OperationResult<OrdenCompraDetalleDto>> ObtenerDetallePortalAsync(int idOrden, int idUsuario);

        // --- Gestión interna (ronda 2) ---

        Task<OperationResult<OrdenCompraDetalleDto>> RecibirOrdenCompraAsync(int idOrden, List<LineaRecibidaDto> recepciones);

        Task<OperationResult<List<OrdenCompraDetalleDto>>> ObtenerOrdenesCompraAsync(int? idProveedor = null, string? estado = null);
    }
}
