namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Mensaje del hilo de una orden de compra (proveedor <-> tienda).
/// Autor ya resuelto para mostrar: nombre de la empresa proveedora o
/// NombreCompleto del usuario interno.
/// </summary>
public record MensajeOrdenCompraDto
{
    public int Id { get; init; }

    public int IdOrdenCompra { get; init; }

    public string Autor { get; init; } = null!;

    public bool EsProveedor { get; init; }

    public string Texto { get; init; } = null!;

    public DateTime FechaCreacion { get; init; }
}