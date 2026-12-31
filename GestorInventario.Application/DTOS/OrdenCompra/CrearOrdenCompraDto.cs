namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Entrada para crear una orden de compra: proveedor destinatario y sus
/// lineas (producto, cantidad y coste unitario pactado, sin IVA — el IVA
/// lo aplica CalculadoraFiscal como en el resto de la app).
/// </summary>
public record CrearOrdenCompraDto
{
    public required int IdProveedor { get; init; }

    public required List<LineaOrdenCompraDto> Lineas { get; init; }

    /// <summary>Codigo de moneda del documento; si viene vacio se usa EUR.</summary>
    public string? Currency { get; init; }

    /// <summary>Condiciones de entrega, acuerdos u observaciones internas.</summary>
    public string? Notas { get; init; }
}
