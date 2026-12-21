namespace GestorInventario.Application.DTOS.Checkout;

/// <summary>
/// Datos de contacto y dirección del pagador necesarios para construir la orden en PayPal.
/// </summary>
public class DatosContactoCheckoutDto
{
    public required string NombreCompleto { get; set; }
    public required string CodigoPostal { get; set; }
    public required string Telefono { get; set; }
    public required string Ciudad { get; set; }
    public required string Line1 { get; set; }
    public required string Line2 { get; set; }
}
