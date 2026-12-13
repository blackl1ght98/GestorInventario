using GestorInventario.Application.Interfaces.MetodosPaginacion;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Infrastructure.Pagination
{
    public class PageLinkGenerator: IPageLinkGenerator
    {
     
        public List<PaginasModel> GenerarListaPaginas(int totalPaginas, int paginaActual, int? radio = 3)
        {

            var paginas = new List<PaginasModel>();

            var paginaAnterior = paginaActual > 1 ? paginaActual - 1 : 1;
            paginas.Add(new PaginasModel(paginaAnterior, paginaActual != 1, "Anterior"));
            for (int i = 1; i <= totalPaginas; i++)
            {

                if (i >= paginaActual - radio && i <= paginaActual + radio)
                {
                    paginas.Add(new PaginasModel(i) { Activa = paginaActual == i });
                }
            }

            var paginaSiguiente = paginaActual < totalPaginas ? paginaActual + 1 : totalPaginas;
            paginas.Add(new PaginasModel(paginaSiguiente, paginaActual != totalPaginas, "Siguiente"));
            return paginas;
        }
       
    }

}

