using System.Diagnostics.CodeAnalysis;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.DTOS;

public class PagedResult<T>

{
    public PagedResult() { }

    /// <summary>Copia los datos de paginación de otro resultado paginado.</summary>
    [SetsRequiredMembers]
    protected PagedResult(PagedResult<T> origen)
    {
        Items = origen.Items;
        Paginas = origen.Paginas;
        TotalPaginas = origen.TotalPaginas;
        PaginaActual = origen.PaginaActual;
        Buscar = origen.Buscar;
    }

    public required List<T> Items { get; set; }
    public required List<PaginasModel> Paginas { get; set; }
    public int TotalPaginas { get; set; }
    public int PaginaActual { get; set; }
    public required string Buscar { get; set; }
    
}
/// <summary>Resultado paginado junto con el contexto en el que se muestra.</summary>
public class PagedResult<T, TContexto> : PagedResult<T>
{
    [SetsRequiredMembers]
    public PagedResult(PagedResult<T> origen, TContexto contexto) : base(origen)
    {
        Contexto = contexto;
    }

    /// <summary>Datos propios de la vista que acompañan a la lista.</summary>
    public TContexto Contexto { get; }
}