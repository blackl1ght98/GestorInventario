using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.RefundRepository
{
    public class RefundRepository:IRefundRepository
    {
        private readonly GestorInventarioContext _context;
       

        public RefundRepository(GestorInventarioContext context)
        {
            _context = context;
           
        }

        public Task<IQueryable<Rembolso>> ObtenerRembolsos()
        {
             return Task.FromResult(_context.Rembolso
            .Include(x => x.Pedido)  
            .AsQueryable());
        }
        public async Task<OperationResult<string>> EliminarRembolso(int id) =>
            await _context.ExecuteFindAndUpdateAsync<Rembolso>(
                new object[] { id },
                rembolso => _context.DeleteEntityAsync(rembolso),
                "Rembolso eliminado con exito");
    }
}
