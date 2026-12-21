

namespace GestorInventario.Application.DTOS.Auth
{
    public record RestorePasswordDto
    {
        public int UserId { get; init; }
        public required string Token { get; init; }
        
       
    }
}
