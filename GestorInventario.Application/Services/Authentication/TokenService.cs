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
        private readonly IJwtTokenGenerator _tokenGenerator;

        public TokenService(
            IUserRepository userRepository,
            IJwtTokenGenerator tokenGenerator)
        {
            _userRepository = userRepository;
            _tokenGenerator = tokenGenerator;
        }

        public async Task<LoginResponseDto> GenerarToken(int usuarioId)
        {
            var usuarioDB = await _userRepository.ObtenerUsuarioPorId(usuarioId);
            if (usuarioDB is null)
                throw new ArgumentException("El usuario no existe en la base de datos.");

            var dto = new TokenUserClaimsDto
            {
                usuarioId = usuarioDB.Id,
                nombreRol = usuarioDB.IdRolNavigation.Nombre,
                userEmail = usuarioDB.Email
            };

            var accessToken = await _tokenGenerator.GenerateAccessTokenAsync(dto);
            var refreshToken = await _tokenGenerator.GenerateRefreshTokenAsync(dto);

            return new LoginResponseDto
            {
                Id = dto.usuarioId,
                Token = accessToken,
                Rol = dto.nombreRol,
                RefreshToken = refreshToken
            };
        }
    }
    }

