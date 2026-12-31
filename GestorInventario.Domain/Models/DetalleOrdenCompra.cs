using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class DetalleOrdenCompra
{
    public int Id { get; set; }

    public int IdOrdenCompra { get; set; }

    public int IdProducto { get; set; }

    public int Cantidad { get; set; }

    public decimal CostoUnitario { get; set; }

    public int CantidadRecibida { get; set; }

    public decimal Subtotal { get; set; }

    public virtual OrdenesCompra IdOrdenCompraNavigation { get; set; } = null!;

    public virtual Productos IdProductoNavigation { get; set; } = null!;
}
