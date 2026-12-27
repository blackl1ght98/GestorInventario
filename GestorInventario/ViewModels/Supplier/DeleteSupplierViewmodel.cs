namespace GestorInventario.ViewModels.Supplier
{
    public class DeleteSupplierViewmodel
    {
        public int Id { get; set; }
        public string NombreProveedor { get; set; } = null!;
        public string Contacto { get; set; } = null!;
        public string Direccion { get; set; } = null!;
    }
}
