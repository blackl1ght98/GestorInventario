using System.Linq.Expressions;
using GestorInventario.Application.DTOS;
using GestorInventario.Application.Interfaces.MetodosPaginacion;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Pagination
{
    public class PaginationService: IPaginationService
    {
        private readonly IPageLinkGenerator _pageLinkGenerator;

        public PaginationService(IPageLinkGenerator generarPaginas)
        {
            _pageLinkGenerator = generarPaginas;
        }

        public async Task<PaginationResult<T>> PaginarAsync<T>(IQueryable<T> query, Paginacion paginacion)
        {
            var totalItems = await query.CountAsync();

            var totalPaginas = (int)Math.Ceiling((double)totalItems / paginacion.CantidadAMostrar);

            // Validación de página
            if (paginacion.Pagina < 1)
                paginacion.Pagina = 1;
            else if (paginacion.Pagina > totalPaginas && totalPaginas > 0)
                paginacion.Pagina = totalPaginas;

            var items = await query
                .Skip((paginacion.Pagina - 1) * paginacion.CantidadAMostrar)
                .Take(paginacion.CantidadAMostrar)
                .ToListAsync();

            var paginas = _pageLinkGenerator.GenerarListaPaginas(totalPaginas, paginacion.Pagina, paginacion.Radio);

            return new PaginationResult<T>(items, totalItems, totalPaginas, paginacion.Pagina, paginas);
        }

        public PaginationResult<T> PaginarSinTotal<T>(List<T> items,int paginaActual,bool hasNextPage,int cantidadAMostrar,int radio = 3)
        {
            // Estimamos el total de páginas
            // Si hay página siguiente → asumimos al menos una más
            // Si no hay → estamos en la última
            int totalPaginasEstimado = hasNextPage ? paginaActual + 1 : paginaActual;

            // Validación de página (por seguridad)
            if (paginaActual < 1)
                paginaActual = 1;

            // Generamos las páginas visibles usando la estimación
            var paginas = _pageLinkGenerator.GenerarListaPaginas(
                totalPaginas: totalPaginasEstimado,
                paginaActual: paginaActual,
                radio: radio
            );

            return new PaginationResult<T>(
                items: items,
                totalItems: null,                    
                totalPaginas: totalPaginasEstimado,
                paginaActual: paginaActual,
                paginas: paginas
            );
        }

        public async Task<PagedViewModel<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(IQueryable<TOrigen> query,
            Paginacion paginacion, Expression<Func<TOrigen, TDestino>> mapper)
        {
            var resultado = await PaginarAsync(query, paginacion);
            var items = resultado.Items.Select(mapper.Compile()).ToList();
            return new PagedViewModel<TDestino>
            {
                Items = items,
                Paginas = resultado.Paginas.ToList(),
                PaginaActual = resultado.PaginaActual,
                TotalPaginas = resultado.TotalPaginas,
                Buscar = paginacion.Buscar

            };
        }
        /// <summary>Pagina, mapea y convierte el resultado en un viewmodel propio.</summary>
        public async Task<TViewModel> PaginarYMapearAsync<TOrigen, TDestino, TViewModel>(
            IQueryable<TOrigen> query,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper,
            Func<PagedViewModel<TDestino>, TViewModel> construir)
        {
            var paginado = await PaginarYMapearAsync(query, paginacion, mapper);
            return construir(paginado);
        }
    }

   

}

