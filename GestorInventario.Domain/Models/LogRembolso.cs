using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class LogRembolso
{
    public int Id { get; set; }

    public string NumeroPedido { get; set; } = null!;

    public string NombreCliente { get; set; } = null!;

    public string EmailCliente { get; set; } = null!;

    public DateTime FechaRembolso { get; set; }

    public string MotivoRembolso { get; set; } = null!;

    public string EstadoRembolso { get; set; } = null!;

    public bool ReembolsoCompletado { get; set; }

    public int UsuarioId { get; set; }

    public int PedidoId { get; set; }

    public decimal MontoRembolsado { get; set; }

    public string Currency { get; set; } = null!;

    public string RefundIdPayPal { get; set; } = null!;

    public string TipoRembolso { get; set; } = null!;

    public DateTime FechaCreacion { get; set; }

    public int? UsuarioQueRegistro { get; set; }
}
