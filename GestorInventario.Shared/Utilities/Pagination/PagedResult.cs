using System.Diagnostics.CodeAnalysis;

namespace GestorInventario.Shared.Utilities.Pagination;

/// <summary>Resultado paginado para la vista, con el texto de búsqueda.</summary>
public record PagedResult<T> : PaginationResult<T>
{
    /// <summary>Crea el resultado de la vista a partir del resultado de paginar.</summary>
    [SetsRequiredMembers]
    public PagedResult(PaginationResult<T> origen, string buscar) : base(origen)
    {
        Buscar = buscar;
    }

    public required string Buscar { get; init; }
}

/// <summary>Resultado paginado junto con el contexto en el que se muestra.</summary>
public record PagedResult<T, TContexto> : PagedResult<T>
{
    [SetsRequiredMembers]
    public PagedResult(PagedResult<T> origen, TContexto contexto) : base(origen)
    {
        Contexto = contexto;
    }

    /// <summary>Datos propios de la vista que acompañan a la lista.</summary>
    public TContexto Contexto { get; }
}