using System.Linq.Expressions;
using GestorInventario.Application.DTOS;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaginationService
    {
        PaginationResult<T> PaginarSinTotal<T>(List<T> items,int paginaActual,bool hasNextPage,int cantidadAMostrar,int radio = 3);
        Task<PaginationResult<T>> PaginarAsync<T>(IQueryable<T> query, Paginacion paginacion);

        Task<PagedViewModel<TDestino>> PaginarYMapearAsync<TOrigen, TDestino>(IQueryable<TOrigen> query,
            Paginacion paginacion, Expression<Func<TOrigen, TDestino>> mapper);

        Task<TViewModel> PaginarYMapearAsync<TOrigen, TDestino, TViewModel>(
            IQueryable<TOrigen> query,
            Paginacion paginacion,
            Expression<Func<TOrigen, TDestino>> mapper,
            Func<PagedViewModel<TDestino>, TViewModel> construir);
    }
}
