namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Salida de la creacion de una orden de compra: identificador y numero
/// de documento asignado (formato OC-YYYY-NNNN).
/// </summary>
public record OrdenCompraCreadaDto
{
    public required int Id { get; init; }

    public required string NumeroOrden { get; init; }
}
