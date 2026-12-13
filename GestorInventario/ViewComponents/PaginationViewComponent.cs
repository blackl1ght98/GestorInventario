using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using Microsoft.AspNetCore.Mvc;

namespace GestorInventario.ViewComponents;

/// <summary>
/// Renderiza la paginación compartida en todas las vistas de listado.
/// Recibe los datos ya generados por PageLinkGenerator y no impone
/// ningún tipo de modelo principal, por lo que se puede insertar en
/// cualquier vista independientemente de sus demás propiedades.
/// </summary>
public class PaginationViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(
        List<PaginasModel> paginas,
        string? buscar = null,
        string action = "Index",
        string? controller = null,
        object? parametrosAdicionales = null)
    {
        var model = new PaginationViewModel
        {
            Paginas = paginas,
            Buscar = buscar,
            ActionName = action,
            ControllerName = controller ?? ViewContext.RouteData.Values["controller"]?.ToString(),
            ParametrosAdicionales = parametrosAdicionales
        };

        return View("Default", model);
    }
}

/// <summary>
/// Contrato de datos que consume la vista parcial de paginación.
/// </summary>
public sealed class PaginationViewModel
{
    public List<PaginasModel> Paginas { get; set; } = new();
    public string? Buscar { get; set; }
    public string ActionName { get; set; } = "Index";
    public string? ControllerName { get; set; }

    /// <summary>
    /// Parámetros de ruta adicionales que deben incluirse en los enlaces de paginación
    /// (por ejemplo: fechaInicio, fechaFin, estado, etc.) sin romper el comportamiento actual.
    /// </summary>
    public object? ParametrosAdicionales { get; set; }
}
