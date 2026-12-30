namespace GestorInventario.Middlewares;

/// <summary>
/// Aplica headers de seguridad a TODAS las respuestas (estáticos, vistas y
/// errores): anti-MIME-sniffing, anti-clickjacking, referrer y permisos del
/// navegador.
///
/// La CSP va en modo Report-Only a propósito: primero se recogen las
/// violaciones reales en la consola del navegador (PayPal, WebOptimizer,
/// vistas) sin romper nada. Tras auditarlas, se promueve cambiando el nombre
/// del header a "Content-Security-Policy".
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    private const string CspReportOnly =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://www.paypal.com https://www.sandbox.paypal.com https://www.paypalobjects.com https://uri.paypal.com https://t.paypal.com; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob: https://www.paypalobjects.com; " +
        "font-src 'self'; " +
        "connect-src 'self' https://www.paypal.com https://www.sandbox.paypal.com https://api-m.sandbox.paypal.com https://uri.paypal.com; " +
        "frame-src 'self' https://www.paypal.com https://www.sandbox.paypal.com; " +
        "form-action 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'";

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()";
        headers["Content-Security-Policy-Report-Only"] = CspReportOnly;

        await _next(context);
    }
}
