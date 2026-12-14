using GestorInventario.Application.Interfaces.MetodosPaginacion;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Infrastructure.Pagination
{
    public class PageLinkGenerator: IPageLinkGenerator
    {
     
        /// <summary>Genera los enlaces de paginación alrededor de la página actual.</summary>
        public List<PaginasModel> GenerarListaPaginas(int totalPaginas, int paginaActual, int? radio = 3)
        {
            var r = radio ?? 3;
            var paginas = new List<PaginasModel>
            {
                new(Math.Max(paginaActual - 1, 1), paginaActual > 1, "Anterior")
            };

            var inicio = Math.Max(1, paginaActual - r);
            var fin = Math.Min(totalPaginas, paginaActual + r);
            for (var i = inicio; i <= fin; i++)
                paginas.Add(new PaginasModel(i) { Activa = i == paginaActual });

            paginas.Add(new PaginasModel(
                paginaActual < totalPaginas ? paginaActual + 1 : paginaActual,
                paginaActual < totalPaginas,
                "Siguiente"));

            return paginas;
        }
       
    }

}

