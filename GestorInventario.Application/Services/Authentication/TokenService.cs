using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Mappers;
using GestorInventario.Shared.Utilities;


namespace GestorInventario.Application.Services.Authentication
{
    public class TokenService : ITokenService
    {
        private readonly IUserRepository _userRepository;
        private readonly IJwtTokenGenerator _jwtTokenGenerator;

        public TokenService(
            IUserRepository userRepository,
            IJwtTokenGenerator tokenGenerator)
        {
            _userRepository = userRepository;
            _jwtTokenGenerator = tokenGenerator;
        }

        public async Task<OperationResult<TokenResponseDto>> GenerarTokenAsync(int usuarioId)
        {
            var usuarioDB = await _userRepository.ObtenerUsuarioPorIdAsync(usuarioId);
            if (usuarioDB is null)
                return OperationResult<TokenResponseDto>.Fail();

            var dto = UserMapper.MapToTokenClaims(usuarioDB);

            var accessToken = await _jwtTokenGenerator.GenerateAccessTokenAsync(dto);
            var refreshToken = await _jwtTokenGenerator.GenerateRefreshTokenAsync(dto);
            var tokenResponse = new TokenResponseDto
            {
                Token = accessToken,
                RefreshToken = refreshToken
            };
            return OperationResult<TokenResponseDto>.Ok(tokenResponse);
        }
    }
}