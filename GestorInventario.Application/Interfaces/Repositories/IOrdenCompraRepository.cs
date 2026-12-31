using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IOrdenCompraRepository
    {
        //Consulta
        /// <summary>Orden con lineas y navegaciones, para LECTURA (sin tracking).</summary>
        Task<OrdenesCompra?> ObtenerOrdenConDetallesAsync(int id);

        /// <summary>
        /// Orden con lineas RASTREADA: el servicio la modifica y
        /// ActualizarOrdenAsync persiste los cambios (las lineas eliminadas
        /// de la coleccion se borran como huerfanas — IdOrdenCompra es
        /// requerido).
        /// </summary>
        Task<OrdenesCompra?> ObtenerOrdenParaModificarAsync(int id);

        Task<List<OrdenesCompra>> ObtenerOrdenesAsync(int? idProveedor = null, string? estado = null);

        /// <summary>Ultimo NumeroOrden con el prefijo dado (p.ej. "OC-2026-"), para la numeracion MAX+1.</summary>
        Task<string?> ObtenerUltimoNumeroOrdenAsync(string prefijo);

        //Operaciones
        Task<OperationResult<OrdenesCompra>> AgregarOrdenAsync(OrdenesCompra orden);

        Task<OperationResult<OrdenesCompra>> ActualizarOrdenAsync(OrdenesCompra orden);

        // --- Portal del proveedor  ---

        /// <summary>Ordenes del proveedor(es) del usuario dado. El alcance se resuelve en servidor.</summary>
        Task<List<OrdenesCompra>> ObtenerOrdenesParaProveedorAsync(int idUsuario, string? estado = null);

        /// <summary>
        /// Una orden con sus lineas, solo si pertenece al proveedor(es) del usuario
        /// dado. Proteccion anti-IDOR: el filtro de usuario esta en la consulta,
        /// no en quien llama.
        /// </summary>
        Task<OrdenesCompra?> ObtenerOrdenParaProveedorAsync(int idOrden, int idUsuario);

        /// <summary>Ids de usuario vinculados a un proveedor (para notificarle ordenes nuevas).</summary>
        Task<List<int>> ObtenerUsuariosPorProveedorAsync(int idProveedor);

        Task<bool> EsProveedorAsync(int idUsuario);

        

        /// <summary>
        /// Persiste una recepcion en UNA sola transaccion: CantidadRecibida
        /// por linea, stock del producto (Productos.Cantidad += recibido) y
        /// CostoPromedio por media ponderada, junto con el estado de la
        /// orden. orden debe venir de ObtenerOrdenParaModificarAsync
        /// (RASTREADA) para que el SaveChanges recoja los cambios.
        /// </summary>
        Task<OperationResult<string>> RecibirOrdenAsync(
            OrdenesCompra orden, IReadOnlyDictionary<int, int> cantidadesRecibidasPorLinea);
    }
}
