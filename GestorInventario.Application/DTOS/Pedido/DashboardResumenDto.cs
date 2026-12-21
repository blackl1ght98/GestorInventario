namespace GestorInventario.Application.DTOS.Pedido;

public record DashboardResumenDto
{
    public int PedidosPagados { get; init; }
    public int PedidosReembolsados { get; init; }
    public int PedidosEntregados { get; init; }
    public int PedidosCancelados { get; init; }
    public int PedidosHoy { get; init; }
    public int PedidosEsteMes { get; init; }
    public decimal IngresosTotales { get; init; }
    public decimal IngresosMesActual { get; init; }
    public decimal TicketPromedio { get; init; }
}
