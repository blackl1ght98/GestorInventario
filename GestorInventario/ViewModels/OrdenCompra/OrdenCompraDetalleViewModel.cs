namespace GestorInventario.ViewModels.OrdenCompra;

/// <summary>
/// Detalle completo de una orden de compra (cabecera + lineas + mensajes +
/// respuesta del proveedor) para la vista de detalle interna y el portal del
/// proveedor. Propiedades calculadas de presentacion (badge, progreso,
/// respuesta) al estilo de la casa, para que la vista no contenga logica.
/// </summary>
public class OrdenCompraDetalleViewModel
{
    public int Id { get; set; }
    public string NumeroOrden { get; set; } = string.Empty;
    public string NombreProveedor { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public DateTime FechaOrden { get; set; }
    public DateTime? FechaRecepcion { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Iva { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Total { get; set; }
    public string? Notas { get; set; }

    public string? RespuestaProveedor { get; set; }
    public DateTime? FechaRespuestaProveedor { get; set; }
    public string? ComentarioRespuestaProveedor { get; set; }

    public List<LineaOrdenCompraViewModel> Lineas { get; set; } = new();
    public List<MensajeOrdenCompraViewModel> Mensajes { get; set; } = new();

    // --- Avance de la entrega ---

    public int TotalUnidades => Lineas.Sum(l => l.Cantidad);
    public int RecibidasUnidades => Lineas.Sum(l => l.CantidadRecibida);
    public int PendientesUnidades => TotalUnidades - RecibidasUnidades;

    public int PctEntrega =>
        TotalUnidades > 0 ? (int)Math.Round(100.0 * RecibidasUnidades / TotalUnidades) : 0;

    // --- Ventanas de estado ---

    public bool PuedeResponder => Estado == "Pendiente" || Estado == "ParcialRecibida";
    public bool PuedeRecibir => Estado == "Pendiente" || Estado == "ParcialRecibida";
    public bool TienePendiente => Lineas.Any(l => l.Pendiente > 0);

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

    public string MensajeEstado
    {
        get
        {
            var fechaCierre = FechaRecepcion?.ToString("dd/MM/yyyy") ?? "—";
            return Estado switch
            {
                "Pendiente" => "La orden está a la espera de la primera entrega.",
                "ParcialRecibida" when PendientesUnidades > 0 =>
                    $"Recepción parcial registrada: quedan {PendientesUnidades} unidad(es) pendientes de entrega.",
                "ParcialRecibida" => "Recepción parcial registrada.",
                "Recibida" => $"Entrega completa. Cerrada el {fechaCierre}.",
                "Cancelada" => "Esta orden fue cancelada y no admite más recepciones.",
                _ => string.Empty
            };
        }
    }

    // --- Respuesta del proveedor ---

    public bool HayRespuesta => !string.IsNullOrEmpty(RespuestaProveedor);

    public string BadgeRespuesta => RespuestaProveedor == "Confirmada" ? "success" : "warning";

    public string IconoRespuesta =>
        RespuestaProveedor == "Confirmada" ? "bi-check-circle-fill" : "bi-exclamation-triangle-fill";
}