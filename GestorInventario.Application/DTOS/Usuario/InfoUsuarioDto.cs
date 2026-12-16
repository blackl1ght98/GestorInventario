

namespace GestorInventario.Application.DTOS.Usuario
{
    public class InfoUsuarioDto
    {
    
        public required string NombreCompletoUsuario { get; set; }
        public  required string CodigoPostal { get; set; }
        public  required string Telefono { get; set; }
        public required string Ciudad { get; set; }       
        public required string Line1 { get; set; }
        public required string Line2 { get; set; }
    }                           
}