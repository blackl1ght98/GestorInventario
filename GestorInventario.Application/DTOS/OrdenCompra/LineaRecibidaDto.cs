namespace GestorInventario.Application.DTOS.OrdenCompra;

/// <summary>
/// Cantidad recibida por linea en <c>RecibirOrdenCompraAsync</c>: unidades
/// que llegan fisicamente de esa linea (0 = nada en esa linea).
/// </summary>
public record LineaRecibidaDto
{
    public required int IdLinea { get; init; }

    public required int CantidadRecibida { get; init; }
}
