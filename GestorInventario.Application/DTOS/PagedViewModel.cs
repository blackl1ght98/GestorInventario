using System.Diagnostics.CodeAnalysis;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.DTOS;

public class PagedViewModel<T>

{
    public PagedViewModel() { }

    /// <summary>Copia los datos de paginación de otro resultado paginado.</summary>
    [SetsRequiredMembers]
    protected PagedViewModel(PagedViewModel<T> origen)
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
public class PagedViewModel<T, TExtra> : PagedViewModel<T>
{
    [SetsRequiredMembers]
    public PagedViewModel(PagedViewModel<T> origen, TExtra extra) : base(origen)
    {
        Extra = extra;
    }

    public TExtra Extra { get; }
}