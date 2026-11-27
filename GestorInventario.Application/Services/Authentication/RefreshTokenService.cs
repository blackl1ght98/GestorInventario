using GestorInventario.Application.DTOS.Auth;
using GestorInventario.Application.DTOS.User;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Services.Authentication
{

    public class RefreshTokenService : IRefreshTokenService
    {
        private readonly ITokenStrategyResolver _resolver;
        private readonly IUserRepository _userRepository;
        public RefreshTokenService(IUserRepository userRepository, ITokenStrategyResolver resolver)
        {
            _resolver = resolver;
            _userRepository=userRepository;
        }

        public async Task<string> GenerateTokenAsync(int usuarioId)
        {
            var usuarioDB = await _userRepository.ObtenerUsuarioPorId(usuarioId);
            var dto = new TokenUserClaimsDto
            {
                usuarioId =  usuarioDB.Id,
                nombreRol = usuarioDB.IdRolNavigation.Nombre,
                userEmail =  usuarioDB.Email,

            };
            return await _resolver.ResolveRefreshToken().GenerarTokenRefresco(dto);
        }
    }
}
