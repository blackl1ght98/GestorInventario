using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;

namespace GestorInventario.Application.Interfaces.Services
{
    public interface IPaginationService
    {
        PaginationResult<T> PaginarSinTotal<T>(List<T> items,int paginaActual,bool hasNextPage,int cantidadAMostrar,int radio = 3);
        Task<PaginationResult<T>> PaginarAsync<T>(IQueryable<T> query, Paginacion paginacion);
    }
}
