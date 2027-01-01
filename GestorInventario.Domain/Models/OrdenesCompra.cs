using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class OrdenesCompra
{
    public int Id { get; set; }

    public string NumeroOrden { get; set; } = null!;

    public int IdProveedor { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaOrden { get; set; }

    public DateTime? FechaRecepcion { get; set; }

    public string Currency { get; set; } = null!;

    public decimal Iva { get; set; }

    public decimal Subtotal { get; set; }

    public decimal Total { get; set; }

    public int IdUsuarioCreador { get; set; }

    public string? Notas { get; set; }

    public DateTime FechaCreacion { get; set; }

    public DateTime? FechaModificacion { get; set; }

    public string? RespuestaProveedor { get; set; }

    public DateTime? FechaRespuestaProveedor { get; set; }

    public string? ComentarioRespuestaProveedor { get; set; }

    public virtual ICollection<DetalleOrdenCompra> DetalleOrdenCompra { get; set; } = new List<DetalleOrdenCompra>();

    public virtual Proveedores IdProveedorNavigation { get; set; } = null!;

    public virtual Usuarios IdUsuarioCreadorNavigation { get; set; } = null!;

    public virtual ICollection<MensajesOrdenCompra> MensajesOrdenCompra { get; set; } = new List<MensajesOrdenCompra>();
}
