using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IOrdenCompraRepository
    {
        // Consultas
        Task<OrdenesCompra?> ObtenerOrdenConDetallesAsync(int id);
        
        Task<OrdenesCompra?> ObtenerOrdenParaModificarAsync(int id);

        Task<List<OrdenesCompra>> ObtenerOrdenesAsync(int? idProveedor = null, string? estado = null);
        
        Task<string?> ObtenerUltimoNumeroOrdenAsync(string prefijo);
    
        Task<List<OrdenesCompra>> ObtenerOrdenesParaProveedorAsync(int idUsuario, string? estado = null);
        
        Task<OrdenesCompra?> ObtenerOrdenParaResponderAsync(int idOrden, int idUsuario);
        Task<OrdenesCompra?> ObtenerOrdenParaAgregarAsync(int idOrden, int idUsuario);
        
        Task<OrdenesCompra?> ObtenerOrdenParaProveedorAsync(int idOrden, int idUsuario);
        
        Task<List<int>> ObtenerUsuariosPorProveedorAsync(int idProveedor);

        Task<bool> EsProveedorAsync(int idUsuario);
        
        // Operaciones
        Task<OperationResult<OrdenesCompra>> AgregarOrdenAsync(OrdenesCompra orden);

        Task<OperationResult<OrdenesCompra>> ActualizarOrdenAsync(OrdenesCompra orden);

        /// <summary>Persiste la recepción, las líneas y el stock en una única transacción.</summary>
        Task<OperationResult<OrdenesCompra>> RecibirOrdenAsync(OrdenesCompra orden);
        Task<OperationResult<string>> AgregarMensajeAsync(MensajesOrdenCompra mensaje);
    }
}
