using System.Linq.Expressions;
using GestorInventario.Application.DTOS;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaginationService
    {
        PaginationResult<T> PaginarSinTotal<T>(List<T> items,int paginaActual,bool hasNextPage,int cantidadAMostrar,int radio = 3);
        Task<PaginationResult<T>> PaginarAsync<T>(IQueryable<T> query, Paginacion paginacion);

        Task<PagedResult<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(IQueryable<TOrigen> query,
            Paginacion paginacion, Expression<Func<TOrigen, TDestino>> mapper);


        Task<PagedResult<TDestino, TExtra>> PaginarYMapearAsync<TOrigen, TDestino, TExtra>(
            IQueryable<TOrigen> query,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper,
            TExtra extra);

        /// <summary>
        /// Pagina y mapea una colección ya en memoria (por ejemplo, resultado de una API externa).
        /// No requiere IQueryable; acepta cualquier colección enumerable.
        /// </summary>
        Task<PagedResult<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(
            IEnumerable<TOrigen> items,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper);
    }
}
