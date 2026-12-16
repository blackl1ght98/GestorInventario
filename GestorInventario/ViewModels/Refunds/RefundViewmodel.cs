namespace GestorInventario.ViewModels.Refunds;

public class RefundViewmodel
{
    public string NombreCliente { get; set; }
    public string EmailCliente { get; set; }
    public DateTime? FechaRembolso { get; set; }
    public string  NumeroPedido { get; set; }
    public string EstadoRembolso { get; set; }
    public string MotivoRembolso { get; set; }
    public int Id { get; set; }
    public string Currency { get; set; }
    public bool RembolsoCompletado { get; set; }
    public decimal MontoRembolsado { get; set; }
    public string RefundIdPaypal { get; set; }
    public string TipoRembolso { get; set; }
    public int UsuarioQueRegistro { get; set; }
    
}