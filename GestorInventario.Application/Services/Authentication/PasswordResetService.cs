using System.Security.Cryptography;
using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Shared.Security;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Services.Authentication
{
    public class PasswordResetService : IPasswordResetService
    {
        private readonly IHashService _hashService;
        private readonly IUserRepository _userRepository;


        public PasswordResetService(IHashService hashService, IUserRepository userRepository)
        {
            _hashService = hashService;
            _userRepository = userRepository;
        }

        public async Task<OperationResult<string>> GenerarPasswordTemporalAsync(string email)
        {
            var correo = await _userRepository.ExisteEmailAsync(email);
            if (!correo)
            {
                return OperationResult<string>.Fail("El correo electronico no existe");
            }

            var usuario = await _userRepository.ObtenerEmailAsync(email);
            if (usuario == null)
                return OperationResult<string>.Fail();

            // Generar y hashear solo cuando el usuario existe.
            var generada = GenerarContrasenaTemporal();
            if (!generada.Success)
                return OperationResult<string>.Fail(generada.Message);

            var contrasenaTemporal = generada.Data!;
            var resultadoHash = _hashService.Hash(contrasenaTemporal);
            var fechaExpiracion = DateTime.UtcNow.AddMinutes(5);

            usuario.TemporaryPassword = resultadoHash.Hash;
            usuario.ResetTokenSalt = resultadoHash.Salt;
            usuario.FechaExpiracionContrasenaTemporal = fechaExpiracion;
            usuario.ResetTokenUsed = false;

            await _userRepository.ActualizarUsuarioAsync(usuario);

            return OperationResult<string>.Ok(contrasenaTemporal, "contraseña restablecida");
        }

        private const int LongitudContrasenaTemporal = 12;
        private const int MaxIntentosGeneracion = 10;

        private const string Mayusculas = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string Minusculas = "abcdefghijklmnopqrstuvwxyz";
        private const string Digitos = "0123456789";
        private const string Especiales = "!@#$%^&*()";

        /// <summary>
        /// Genera una contraseña temporal y la comprueba contra
        /// <see cref="PasswordPolicy.Validate"/>, que es la fuente única de verdad:
        /// si la política incorporase una regla nueva que la construcción actual no
        /// cumpliese, se reintenta en lugar de devolver una contraseña inválida.
        /// </summary>
        private static OperationResult<string> GenerarContrasenaTemporal()
        {
            for (int intento = 1; intento <= MaxIntentosGeneracion; intento++)
            {
                string contrasena = ConstruirContrasenaTemporal();
                string? error = PasswordPolicy.Validate(contrasena);
                if (error is null)
                {
                    // Named argument: evita la sobrecarga Ok(string message), que dejaría Data nulo.
                    return OperationResult<string>.Ok( contrasena,"Contraseña generada exitosamente");
                }
            }

            return OperationResult<string>.Fail(
                "No se pudo generar una contraseña temporal válida según la política.");
        }

        /// <summary>
        /// Construye la contraseña: una instancia de cada clase obligatoria
        /// (mayúscula, minúscula, dígito y carácter especial), relleno con el
        /// alfabeto completo y barajado Fisher-Yates para que las clases
        /// obligatorias no queden siempre al principio. El azar es
        /// criptográfico (<see cref="RandomNumberGenerator"/>).
        /// </summary>
        private static string ConstruirContrasenaTemporal()
        {
            var caracteres = new char[LongitudContrasenaTemporal];
            int posicion = 0;

            foreach (var clase in new[] { Mayusculas, Minusculas, Digitos, Especiales })
            {
                caracteres[posicion++] = clase[RandomNumberGenerator.GetInt32(clase.Length)];
            }

            const string alfabeto = Mayusculas + Minusculas + Digitos + Especiales;
            for (; posicion < LongitudContrasenaTemporal; posicion++)
            {
                caracteres[posicion] = alfabeto[RandomNumberGenerator.GetInt32(alfabeto.Length)];
            }

            for (int i = caracteres.Length - 1; i > 0; i--)
            {
                int j = RandomNumberGenerator.GetInt32(i + 1);
                (caracteres[i], caracteres[j]) = (caracteres[j], caracteres[i]);
            }

            return new string(caracteres);
        }
    }
}