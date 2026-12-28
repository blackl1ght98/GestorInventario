namespace GestorInventario.Domain.enums.Paypal;

/// <summary>
/// Estados posibles de una suscripción de PayPal. Los nombres coinciden con
/// los códigos que PayPal devuelve y con los que se guardan en la columna
/// SubscriptionDetails.Status (varchar(20)), por lo que ToString() es la
/// representación canónica tanto para la BD como para las vistas.
/// </summary>
public enum EstadoSuscripcion
{
    APPROVED,
    ACTIVE,
    SUSPENDED,
    CANCELLED,
    EXPIRED
}
