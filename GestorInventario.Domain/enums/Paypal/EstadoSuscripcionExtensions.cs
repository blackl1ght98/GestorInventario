namespace GestorInventario.Domain.enums.Paypal;

public static class EstadoSuscripcionExtensions
{
    /// <summary>
    /// Convierte el texto almacenado en BD o recibido de PayPal al enum.
    /// Devuelve null cuando el valor no es un estado conocido, para que el
    /// llamador pueda rechazarlo sin lanzar excepciones.
    /// </summary>
    public static EstadoSuscripcion? ToEstadoSuscripcion(this string? valor) =>
        Enum.TryParse<EstadoSuscripcion>(valor, ignoreCase: true, out var estado)
            ? estado
            : null;
}
