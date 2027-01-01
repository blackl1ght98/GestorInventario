namespace GestorInventario.ViewModels.OrdenCompra;

/// <summary>
/// Orden de compra para listados (indice interno y portal del proveedor).
/// El avance de entrega viene precalculado por el mapper (no hace falta
/// arrastrar las lineas de detalle solo para pintar una fila). Propiedades
/// calculadas de presentacion al estilo de la casa (PedidoViewModel).
/// </summary>
public class OrdenCompraListaViewModel
{
    public int Id { get; set; }
    public string NumeroOrden { get; set; } = string.Empty;
    public string NombreProveedor { get; set; } = string.Empty;
    public DateTime FechaOrden { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string Currency { get; set; } = string.Empty;

    public int TotalUnidades { get; set; }
    public int RecibidasUnidades { get; set; }

    // --- Calculadas (presentacion) ---

    public int PctEntrega =>
        TotalUnidades > 0 ? (int)Math.Round(100.0 * RecibidasUnidades / TotalUnidades) : 0;

    public string BadgeColor => Estado switch
    {
        "Pendiente" => "warning",
        "ParcialRecibida" => "info",
        "Recibida" => "success",
        "Cancelada" => "secondary",
        _ => "light text-dark"
    };

    public string IconoEstado => Estado switch
    {
        "Pendiente" => "bi-clock",
        "ParcialRecibida" => "bi-truck",
        "Recibida" => "bi-check-circle-fill",
        "Cancelada" => "bi-x-circle-fill",
        _ => "bi-question-circle"
    };

    public string ColorBarra => Estado switch
    {
        "Pendiente" => "bg-warning",
        "ParcialRecibida" => "bg-info",
        "Recibida" => "bg-success",
        "Cancelada" => "bg-secondary",
        _ => "bg-secondary"
    };
}