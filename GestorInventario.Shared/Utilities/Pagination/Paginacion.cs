namespace GestorInventario.Shared.Utilities.Pagination
{
    public class Paginacion
    {
        public int Pagina
        {
            get;
            set => field = value < 1 ? 1 : value; // 🔹 Evita páginas negativas o 0
        } = 1;

        public int CantidadAMostrar
        {
            get;
            set => field = value <= 0 ? 10 : value; // 🔹 Evita cantidad <= 0
        } = 10;

        public int Radio { get; set; } = 3;
        public string Buscar { get; set; }
    }
}
