namespace GestorInventario.ViewModels.Refunds;

public class RefundViewmodel
{
    public string NombreCliente { get; set; } = null!;
    public string EmailCliente { get; set; } = null!;
    public DateTime? FechaRembolso { get; set; }
    public string  NumeroPedido { get; set; } = null!;
    public string EstadoRembolso { get; set; } = null!;
    public string MotivoRembolso { get; set; } = null!;
    public int Id { get; set; }
    public string Currency { get; set; } = null!;
    public bool RembolsoCompletado { get; set; }
    public decimal MontoRembolsado { get; set; }
    public string RefundIdPaypal { get; set; } = null!;
    public string TipoRembolso { get; set; } = null!;
    public int UsuarioQueRegistro { get; set; }
    
}