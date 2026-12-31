using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class Productos
{
    public int Id { get; set; }

    public string NombreProducto { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public string Imagen { get; set; } = null!;

    public int Cantidad { get; set; }

    public decimal Precio { get; set; }

    public DateTime FechaCreacion { get; set; }

    public DateTime FechaModificacion { get; set; }

    public int IdProveedor { get; set; }

    public string CodigoBarras { get; set; } = null!;

    public string? TipoCodigoBarras { get; set; }

    public string CodigoBarrasImagen { get; set; } = null!;

    // Coste medio (compra) para la valoracion del inventario: se actualiza
    // por media ponderada al recibir mercancia (ordenes de compra, ronda 2).
    // Columna anadida por anadir_costo_promedio_productos.sql (DB-first).
    public decimal CostoPromedio { get; set; }

    public virtual ICollection<DetalleOrdenCompra> DetalleOrdenCompra { get; set; } = new List<DetalleOrdenCompra>();

    public virtual ICollection<DetallePedido> DetallePedido { get; set; } = new List<DetallePedido>();

    public virtual Proveedores IdProveedorNavigation { get; set; } = null!;
}
