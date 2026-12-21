namespace GestorInventario.Application.DTOS.Auth
{
    /// <summary>
    /// Par de tokens emitidos al autenticar: access token y refresh token.
    /// </summary>
    public record TokenResponseDto
    {
        public required string Token { get; init; }
        public required string RefreshToken { get; init; }
    }
}
