using System.Linq.Expressions;
using GestorInventario.Application.Interfaces.MetodosPaginacion;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Shared.Utilities.Pagination;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Pagination
{
    public class PaginationService : IPaginationService
    {
        private readonly IPageLinkGenerator _pageLinkGenerator;

        public PaginationService(IPageLinkGenerator generarPaginas)
        {
            _pageLinkGenerator = generarPaginas;
        }

        // Interno: solo lo usa el override de mapeo. Para el resto, PaginarYMapearAsync.
        private async Task<PaginationResult<T>> PaginarAsync<T>(IQueryable<T> query, Paginacion paginacion)
        {
            var totalItems = await query.CountAsync();

            var totalPaginas = (int)Math.Ceiling((double)totalItems / paginacion.CantidadAMostrar);

            // Validación de página (sin mutar el parámetro de entrada)
            var pagina = paginacion.Pagina;
            if (pagina < 1)
                pagina = 1;
            else if (pagina > totalPaginas && totalPaginas > 0)
                pagina = totalPaginas;

            var items = await query
                .Skip((pagina - 1) * paginacion.CantidadAMostrar)
                .Take(paginacion.CantidadAMostrar)
                .ToListAsync();

            var paginas = _pageLinkGenerator.GenerarListaPaginas(totalPaginas, pagina, paginacion.Radio);

            return new PaginationResult<T>(items, totalItems, totalPaginas, pagina, paginas);
        }

        /// <summary>
        /// Construye el resultado para una página que ya viene paginada de la fuente
        /// externa (p. ej. la API de PayPal): aquí no se vuelve a cortar la lista.
        /// </summary>
        private PaginationResult<T> ConstruirResultadoPaginaExterna<T>(List<T> items, int paginaActual,
            bool hasNextPage, int cantidadAMostrar, int radio = 3)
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

        /// <summary>
        /// Pagina y mapea una colección ya en memoria (por ejemplo, resultado de una API externa).
        /// No requiere IQueryable; acepta cualquier colección enumerable.
        /// </summary>
        public Task<PagedResult<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(
            IEnumerable<TOrigen> items,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper,
            bool hasNextPage = true)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (paginacion == null) throw new ArgumentNullException(nameof(paginacion));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            var itemsList = items.ToList();

            var paginado = ConstruirResultadoPaginaExterna(
                itemsList,
                paginacion.Pagina,
                hasNextPage,
                paginacion.CantidadAMostrar,
                paginacion.Radio);

            // Compilar una sola vez, no por elemento.
            var mapperCompilado = mapper.Compile();
            var resultadoIntermedio = new PaginationResult<TDestino>
            {
                Items = paginado.Items.Select(mapperCompilado).ToList(),
                Paginas = paginado.Paginas,
                TotalPaginas = paginado.TotalPaginas,
                PaginaActual = paginado.PaginaActual
            };

            return Task.FromResult(new PagedResult<TDestino>(resultadoIntermedio, paginacion.Buscar));
        }

        /// <summary>Pagina y mapea en la propia consulta SQL.</summary>
        public async Task<PagedResult<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(
            IQueryable<TOrigen> query,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper)
        {
            var resultado = await PaginarAsync(query.Select(mapper), paginacion);
            return new PagedResult<TDestino>(resultado, paginacion.Buscar);
        }


        /// <summary>Pagina, mapea y adjunta datos extra para la vista.</summary>
        public async Task<PagedResult<TDestino, TExtra>> PaginarYMapearAsync<TOrigen, TDestino, TExtra>(
            IQueryable<TOrigen> query,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper,
            TExtra extra)
        {
            var paginado = await PaginarYMapearAsync(query, paginacion, mapper);
            return new PagedResult<TDestino, TExtra>(paginado, extra);
        }
    }
}