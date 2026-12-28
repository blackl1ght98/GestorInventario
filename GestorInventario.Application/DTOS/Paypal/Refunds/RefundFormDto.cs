namespace GestorInventario.Application.DTOS.Paypal.Refunds
{
    /// <summary>
    /// Datos del formulario de solicitud de reembolso que envía la vista.
    /// </summary>
    public record RefundFormDto
    {
      
        public required string NumeroPedido { get; init; }
  
        public required string NombreCliente { get; init; }
      
        public required string EmailCliente { get; init; }
    
        public DateTime FechaRembolso { get; init; }
      
        public required string MotivoRembolso { get; init; }
    }
}
