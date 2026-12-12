namespace GestorInventario.Application.DTOS.Auth;

public record ResendConfirmationDto
{
    public required string Email { get; set; }
}
