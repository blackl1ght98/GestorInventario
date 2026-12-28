namespace GestorInventario.Shared.Utilities.Pagination
{
    public class Paginacion
    {
        /// <summary>
        /// Tamaño de página por defecto. Se usa tanto en el inicializador como en el
        /// setter: antes había 10 por inicializador y 12 como fallback del setter, así
        /// que el valor mostrado dependía de si llegaba o no el parámetro en la query.
        /// </summary>
        public const int DefaultPageSize = 12;

        public int Pagina
        {
            get;
            set => field = value < 1 ? 1 : value; // Evita páginas negativas o 0
        } = 1;

        public int CantidadAMostrar
        {
            get;
            set => field = value <= 0 ? DefaultPageSize : value; // Evita cantidad <= 0
        } = DefaultPageSize;

        public int Radio
        {
            get;
            set => field = value < 0 ? 0 : value; // Un radio negativo no tiene sentido
        } = 3;

        public string Buscar { get; set; } = string.Empty;
    }
}
