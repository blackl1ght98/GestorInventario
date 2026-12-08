using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Shared.Utilities;


namespace GestorInventario.Application.Services.Authentication
{
    public class TokenService : ITokenService
    {
        private readonly IUserRepository _userRepository;
        private readonly IJwtTokenGenerator _tokenGenerator;

        public TokenService(
            IUserRepository userRepository,
            IJwtTokenGenerator tokenGenerator)
        {
            _userRepository = userRepository;
            _tokenGenerator = tokenGenerator;
        }

        public async Task<OperationResult<LoginResponseDto>> GenerarToken(int usuarioId)
        {
            var usuarioDB = await _userRepository.ObtenerUsuarioPorId(usuarioId);
            if (usuarioDB is null)
                return OperationResult<LoginResponseDto>.Fail();

            var dto = new TokenUserClaimsDto
            {
                usuarioId = usuarioDB.Id,
                nombreRol = usuarioDB.IdRolNavigation.Nombre,
                userEmail = usuarioDB.Email
            };

            var accessToken = await _tokenGenerator.GenerateAccessTokenAsync(dto);
            var refreshToken = await _tokenGenerator.GenerateRefreshTokenAsync(dto);
            var loginResponseDto = new LoginResponseDto
            {
                Id = dto.usuarioId,
                Token = accessToken,
                Rol = dto.nombreRol,
                RefreshToken = refreshToken
            };
            return OperationResult<LoginResponseDto>.Ok(loginResponseDto);
        }
    }
}