using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.Repositories
{
    public interface IRegistroIntentosAccesoRepository
    {
        //Consulta
        /// <summary>
        /// Momentos (UTC) de los intentos fallidos de un email desde una fecha.
        /// El email debe llegar ya normalizado (trim + minúsculas).
        /// </summary>
        Task<List<DateTime>> ObtenerFallosRecientesAsync(string emailNormalizado, DateTime desdeUtc);

        //Operaciones
        Task<OperationResult<RegistroIntentoAcceso>> AgregarIntentoAsync(RegistroIntentoAcceso registro);
    }
}
