namespace GestorInventario.Shared.Utilities.Pagination
{
    public record PaginationResult<T>
    {
       
        public List<T> Items { get; init; } = new();
        public int? TotalItems { get; init; }
        public int TotalPaginas { get; init; }
        public int PaginaActual { get; init; }
        public List<PaginasModel> Paginas { get; init; } = new();
        public PaginationResult() { }
        // Constructor completo (con totalItems conocido)
        public PaginationResult(List<T> items, int? totalItems, int totalPaginas, int paginaActual, List<PaginasModel> paginas)
        {
            Items = items;
            TotalItems = totalItems;
            TotalPaginas = totalPaginas;
            PaginaActual = paginaActual;
            Paginas = paginas;
        }
        

    }
}
