namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Lectura completa de una orden de compra (cabecera + lineas) para el
/// detalle y, en su momento, para las vistas del portal interno y del
/// proveedor.
/// </summary>
public record OrdenCompraDetalleDto
{
    public int Id { get; init; }

    public string NumeroOrden { get; init; } = null!;

    public int IdProveedor { get; init; }

    public string NombreProveedor { get; init; } = null!;

    public string Estado { get; init; } = null!;

    public DateTime FechaOrden { get; init; }

    public DateTime? FechaRecepcion { get; init; }

    public string Currency { get; init; } = null!;

    public decimal Iva { get; init; }

    public decimal Subtotal { get; init; }

    public decimal Total { get; init; }

    public int IdUsuarioCreador { get; init; }

    public string? Notas { get; init; }

    // --- Respuesta del proveedor (ronda 3) ---

    /// <summary>Confirmada u Observada; null = el proveedor aún no responde.</summary>
    public string? RespuestaProveedor { get; init; }

    public DateTime? FechaRespuestaProveedor { get; init; }

    public string? ComentarioRespuestaProveedor { get; init; }

    /// <summary>Hilo de mensajes proveedor <-> tienda, en orden cronológico.</summary>
    public List<MensajeOrdenCompraDto> Mensajes { get; init; } = new();

    public List<LineaOrdenCompraDetalleDto> Lineas { get; init; } = new();
}
