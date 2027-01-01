using GestorInventario.Application.DTOS.OrdenCompra;
using GestorInventario.Domain.enums.OrdenCompra;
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

        // --- Respuesta del proveedor y mensajes (ronda 3) ---

        /// <summary>
        /// El proveedor confirma u objeta la orden (Observada exige motivo).
        /// Anti-IDOR: la orden se trae con query acotada al proveedor del
        /// usuario de sesion. Ventana de respuesta: Pendiente/ParcialRecibida.
        /// </summary>
        Task<OperationResult<OrdenCompraDetalleDto>> ResponderOrdenAsync(
            int idOrden, int idUsuario, TipoRespuestaProveedor respuesta, string? comentario);

        /// <summary>
        /// Mensaje del hilo de la orden. esProveedor=true valida la propiedad
        /// via query anti-IDOR; esProveedor=false exige IsAdmin() (defensa en
        /// profundidad; el controller interno ya lleva la politica EsAdministrador).
        /// </summary>
        Task<OperationResult<OrdenCompraDetalleDto>> AgregarMensajeAsync(
            int idOrden, int idUsuario, string texto, bool esProveedor);
    }
}
