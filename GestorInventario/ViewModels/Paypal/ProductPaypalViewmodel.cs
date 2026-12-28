namespace GestorInventario.ViewModels.Paypal
{
    public record ProductPaypalViewmodel
    {
        public required string Id { get; init; }
        public required string Nombre { get; init; }
        public required string Descripcion { get; init; }
    }
}
