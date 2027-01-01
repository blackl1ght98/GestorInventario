using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class MensajesOrdenCompra
{
    public int Id { get; set; }

    public int IdOrdenCompra { get; set; }

    public int IdUsuarioAutor { get; set; }

    public bool EsProveedor { get; set; }

    public string Texto { get; set; } = null!;

    public DateTime FechaCreacion { get; set; }

    public virtual OrdenesCompra IdOrdenCompraNavigation { get; set; } = null!;

    public virtual Usuarios IdUsuarioAutorNavigation { get; set; } = null!;
}
