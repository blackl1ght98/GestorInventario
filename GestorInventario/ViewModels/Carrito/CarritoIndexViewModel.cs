using Microsoft.AspNetCore.Mvc.Rendering;

namespace GestorInventario.ViewModels.Carrito;

/// <summary>
/// Vista completa del carrito: todas las líneas (sin paginar) y sus totales.
/// </summary>
public class CarritoIndexViewModel
{
    public List<CarritoViewmodel> Items { get; init; } = new();

    public decimal Subtotal { get; init; }
    public decimal Impuestos { get; init; }
    public decimal Total { get; init; }

    public required SelectList Monedas { get; init; }
}
