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

        // Operaciones
        // AddEntityAsync a secas y no ExecuteWriteAsync: un INSERT de
        // auditoría de una fila no necesita transacción explícita (la
        // atomicidad la da el propio statement) y el proveedor InMemory de
        // los tests no soporta BeginTransactionAsync. La excepción de BD
        // propaga y el fail-open sigue viviendo en el servicio.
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
