using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.Context;

public record CarritoContexto
{

    public decimal Subtotal { get; set; }
    public decimal Impuestos { get; set; }
    public decimal Total { get; set; }
    public required SelectList Monedas { get; set; }
}
    
    
