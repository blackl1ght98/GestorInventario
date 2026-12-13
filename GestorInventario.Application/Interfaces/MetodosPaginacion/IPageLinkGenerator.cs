using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.Interfaces.MetodosPaginacion
{
    public interface IPageLinkGenerator
    {
        List<PaginasModel> GenerarListaPaginas(int totalPaginas, int paginaActual, int? radio = 3);
      
    }
}
