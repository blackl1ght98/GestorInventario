namespace GestorInventario.Application.DTOS.Producto
{
    /// <summary>
    /// Entrada del alta de producto desde la capa web, incluido el archivo de imagen subido.
    /// </summary>
    public class CrearProductoConImagenDto
    {

        public required string NombreProducto { get; set; }
        public required string Descripcion { get; set; }
        public int Cantidad { get; set; }
        public byte[]? ArchivoImagenBytes { get; set; }
        public string? ArchivoImagenNombre { get; set; }
        public decimal Precio { get; set; }
        public int IdProveedor { get; set; }

    }
}
