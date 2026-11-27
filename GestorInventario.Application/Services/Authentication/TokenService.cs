using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.DTOS.User;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Services.Authentication
{
    public class TokenService : ITokenService
    {
        private readonly IUserRepository _userRepository;
        private readonly ITokenStrategyResolver _tokenStrategyResolver;
        private readonly IRefreshTokenService _refreshTokenService;

        public TokenService(
            IUserRepository userRepository,
            ITokenStrategyResolver tokenStrategyResolver,
            IRefreshTokenService refreshTokenService)
        {
            _userRepository = userRepository;
            _tokenStrategyResolver = tokenStrategyResolver;
            _refreshTokenService = refreshTokenService;
        }

        public async Task<LoginResponseDto> GenerarToken(int usuarioId)
        {
            // 1. Obtener el usuario fresco de la base de datos
            var usuarioDB = await _userRepository.ObtenerUsuarioPorId(usuarioId);
            if (usuarioDB is null)
                throw new ArgumentException("El usuario no existe en la base de datos.");
            var dto = new TokenUserClaimsDto
            {
                usuarioId =  usuarioDB.Id,
                nombreRol = usuarioDB.IdRolNavigation.Nombre,
                userEmail =  usuarioDB.Email,

            };
            // 2. Generar el Access Token usando la estrategia correspondiente
            var tokenPrincipal = await _tokenStrategyResolver.ResolveToken().GenerateTokenAsync(dto);

            // 3. Generar el Refresh Token
            var tokenRefresco = await _refreshTokenService.GenerateTokenAsync(usuarioDB.Id);

            // 4. Combinar todo en la respuesta final
            return new LoginResponseDto
            {
                Id = tokenPrincipal.Id,
                Token = tokenPrincipal.Token,
                Rol = tokenPrincipal.Rol,
                RefreshToken = tokenRefresco
            };
        }
    }
}
