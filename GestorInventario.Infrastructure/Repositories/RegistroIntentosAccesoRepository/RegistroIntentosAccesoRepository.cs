using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.RegistroIntentosAccesoRepository
{
    public class RegistroIntentosAccesoRepository : IRegistroIntentosAccesoRepository
    {
        private readonly GestorInventarioContext _context;

        public RegistroIntentosAccesoRepository(GestorInventarioContext context)
        {
            _context = context;
        }

        // Consulta: momentos (UTC) de los intentos fallidos de un email desde una fecha.
        public async Task<List<DateTime>> ObtenerFallosRecientesAsync(string emailNormalizado, DateTime desdeUtc) =>
            await _context.RegistroIntentoAcceso
                .Where(r => r.EmailIntentado == emailNormalizado
                         && !r.Exitoso
                         && r.IntentoUtc >= desdeUtc)
                .Select(r => r.IntentoUtc)
                .ToListAsync();

       
        public async Task<OperationResult<RegistroIntentoAcceso>> AgregarIntentoAsync(RegistroIntentoAcceso registro)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(registro);
                return OperationResult<RegistroIntentoAcceso>.Ok();
            });
       
        }
    }
}
