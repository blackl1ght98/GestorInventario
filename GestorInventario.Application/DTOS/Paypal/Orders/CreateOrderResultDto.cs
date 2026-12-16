namespace GestorInventario.Application.DTOS.Paypal.Orders;



public record CreateOrderResultDto
{
    public required string OrderId { get; init; }
    public required string ApprovalUrl { get; init; }
    public string? Status { get; init; }
}