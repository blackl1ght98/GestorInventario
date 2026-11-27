using GestorInventario.Application.DTOS.User;
using GestorInventario.Domain.Models;

namespace GestorInventario.Application.Mappers;

public static class UserMapper
{
    public static Usuarios MapToDto(RegisterUserDto dto)
    {
        return new Usuarios
        {
            Email = dto.Email,
            NombreCompleto = dto.NombreCompleto,
            FechaNacimiento = dto.FechaNacimiento ?? default,
            Telefono = dto.Telefono,
            Direccion = dto.Direccion,
            Ciudad = dto.Ciudad,
            CodigoPostal = dto.CodigoPostal,
            BajaUsuario = false,
            ConfirmacionEmail = false,
            EmailVerificationToken = null,
            ResetTokenSalt = null,
            ResetTokenUsed = null,
            TemporaryPassword = null,
            FechaExpiracionContrasenaTemporal = null,
        };
    }

    public static EditUserDto MapToDto(Usuarios dto)
    {
       
        return new EditUserDto
        {
            Email = dto.Email,
            NombreCompleto = dto.NombreCompleto,
            FechaNacimiento = dto.FechaNacimiento ,
            Telefono = dto.Telefono ?? string.Empty,
            Direccion = dto.Direccion,
            Ciudad = dto.Ciudad,
            CodigoPostal = dto.CodigoPostal,
        };

    }

   
   
}