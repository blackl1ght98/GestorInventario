namespace GestorInventario.Application.DTOS.Orders;

public record DashboardResumenDto
{
    public int PedidosPagados { get; init; }
    public int PedidosDevueltos { get; init; }
    public int PedidosEntregados { get; init; }
    public int PedidosCancelados { get; init; }
    public int PedidosHoy { get; init; }
    public int PedidosEsteMes { get; init; }
    public decimal IngresosTotales { get; init; }
    public decimal IngresosMesActual { get; init; }
    public decimal TicketPromedio { get; init; }
}
