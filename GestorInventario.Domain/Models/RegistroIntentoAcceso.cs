using System;
using System.Collections.Generic;

namespace GestorInventario.Domain.Models;

public partial class RegistroIntentoAcceso
{
    public int Id { get; set; }

    public int? UsuarioId { get; set; }

    public string EmailIntentado { get; set; } = null!;

    public DateTime IntentoUtc { get; set; }

    public bool Exitoso { get; set; }

    public string Fase { get; set; } = null!;

    public string? MotivoFallo { get; set; }

    public string? IpOrigen { get; set; }

    public string? UserAgent { get; set; }
}
