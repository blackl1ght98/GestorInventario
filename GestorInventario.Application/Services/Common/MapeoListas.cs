namespace GestorInventario.Application.Services.Common;

/// <summary>
/// Mapeo de colecciones cuando NO se necesita paginar.
/// Para listas paginadas usar IPaginationService.PaginarYMapearAsync.
/// </summary>
public static class MapeoListas
{
    /// <summary>Mapea la colección y devuelve la lista resultante.</summary>
    public static List<TDestino> Mapear<TOrigen, TDestino>(
        this IEnumerable<TOrigen> origen,
        Func<TOrigen, TDestino> mapper)
    {
        ArgumentNullException.ThrowIfNull(origen);
        ArgumentNullException.ThrowIfNull(mapper);

        return origen.Select(mapper).ToList();
    }

    /// <summary>
    /// Mapea la colección y construye el resultado final a partir de la lista ya mapeada,
    /// de modo que los cálculos derivados (totales, contexto de vista) se hagan en el mismo
    /// paso. Es el equivalente sin paginación de PaginarYMapearAsync.
    /// </summary>
    public static TResultado Mapear<TOrigen, TDestino, TResultado>(
        this IEnumerable<TOrigen> origen,
        Func<TOrigen, TDestino> mapper,
        Func<List<TDestino>, TResultado> construirResultado)
    {
        ArgumentNullException.ThrowIfNull(construirResultado);

        var mapeados = origen.Mapear(mapper);
        return construirResultado(mapeados);
    }
}
