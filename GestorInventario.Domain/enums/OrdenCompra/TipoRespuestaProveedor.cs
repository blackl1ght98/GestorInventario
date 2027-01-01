namespace GestorInventario.Domain.enums.OrdenCompra
{
    /// <summary>
    /// Respuesta del proveedor a una orden de compra. Se persiste como
    /// string via ToString(), segun la convencion de la casa (igual que
    /// EstadoOrdenCompra).
    /// </summary>
    public enum TipoRespuestaProveedor
    {
        /// <summary>El proveedor acepta la orden tal cual.</summary>
        Confirmada,

        /// <summary>El proveedor senala un incidencia; exige comentario con el motivo.</summary>
        Observada
    }
}