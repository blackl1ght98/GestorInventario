namespace GestorInventario.Infrastructure.Caching;

/// <summary>
/// Redis está configurado pero no disponible. En ese caso la aplicación falla
/// cerrado en lugar de usar memoria: con varias instancias cada una tendría su
/// propio jti/código, y un token emitido en una no valdría en otra.
/// </summary>
public sealed class RedisRequeridoException : InvalidOperationException
{
    public RedisRequeridoException()
        : base("Redis está configurado pero no está conectado. El almacenamiento en memoria solo se permite cuando no hay Redis configurado: en multi-instancia haría que los tokens no fueran válidos entre réplicas.")
    {
    }
}
