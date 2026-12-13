using GestorInventario.Application.DTOS.Rembolso;


using GestorInventario.Shared.Utilities;
using GestorInventario.Shared.Utilities.Pagination;


namespace GestorInventario.ViewModels.Refunds
{
    public class RefundsViewModel
    {
        public required List<RefundDtoViewmodel> Rembolsos { get; set; }  
        public required List<PaginasModel> Paginas { get; set; }  
        public int TotalPaginas { get; set; }
        public int PaginaActual { get; set; }
        public required string Buscar { get; set; }
    }
}