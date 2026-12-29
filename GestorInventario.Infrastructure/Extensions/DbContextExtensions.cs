using GestorInventario.Domain.Models;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Extensions
{
    public static class DbContextExtensions
    {
        /// <summary>Includes comunes de PayPalPaymentDetails; el flag controla solo Refunds.</summary>
        public static IQueryable<PayPalPaymentDetails> ConDetallesDePago(
            this IQueryable<PayPalPaymentDetails> query, bool incluirReembolsos)
        {
            query = query
                .Include(d => d.PayPalPaymentItems)
                .Include(d => d.PayPalPaymentCaptures)
                .Include(d => d.PayPalPaymentShipping);

            return incluirReembolsos
                ? query.Include(d => d.PayPalPaymentRefunds)
                : query;
        }


      

    

        public static IQueryable<DetallePedido> DelPedido(
            this IQueryable<DetallePedido> query, int pedidoId) =>
            query.Where(d => d.PedidoId == pedidoId);

        public static IQueryable<DetallePedido> ConProducto(
            this IQueryable<DetallePedido> query, bool conProveedor = false)
        {
            query = query.Include(d => d.Producto);
            return conProveedor ? query.Include(d => d.Producto.IdProveedorNavigation) : query;
        }

        public static IQueryable<Productos> ConProveedor(this IQueryable<Productos> query) =>
            query.Include(p => p.IdProveedorNavigation);

        public static IQueryable<Proveedores> ConUsuario(
            this IQueryable<Proveedores> query, bool incluirUsuario = false) =>
            incluirUsuario ? query.Include(p => p.IdUsuarioNavigation) : query;
      

     
     
        public static void EntityModified<T>(this DbContext context, T entity) where T : class
        {
            context.Entry(entity).State = EntityState.Modified;

        }

        public static async Task UpdateEntityAsync<T>(this DbContext context, T entity) where T : class
        {
            context.Set<T>().Update(entity);
            await context.SaveChangesAsync();
        }

      
        public static async Task AddEntityAsync<T>(this DbContext context, T entity) where T : class
        {
              context.Set<T>().Add(entity);
              await context.SaveChangesAsync();
          
        }

        public static async Task DeleteEntityAsync<T>(this DbContext context, T entity) where T : class
        {
            
            context.Set<T>().Remove(entity);
            await context.SaveChangesAsync();
        }
        public static async Task<bool> DeleteWithChildrenAsync<TParent, TChild>(
            this DbContext context, 
            TParent parent, 
            IEnumerable<TChild> children) 
            where TParent : class 
            where TChild : class
        {
            return await context.ExecuteInTransactionAsync(async () =>
            {
                // 1. Borrar los hijos primero si existen
                var childList = children?.ToList();
                if (childList != null && childList.Any())
                {
                    context.Set<TChild>().RemoveRange(childList);
                }

                // 2. Borrar el padre
                context.Set<TParent>().Remove(parent);

                // 3. Guardar todo en la base de datos de forma atómica
                await context.SaveChangesAsync();

                return true; 
            });
        }
        public static async Task<TResult> ExecuteInTransactionAsync<TResult>(this DbContext context, Func<Task<TResult>> operation)
        {
            // Los proveedores no relacionales (p.ej. InMemory en tests) no
            // tienen transacciones reales: BeginTransactionAsync lanzaría.
            // La operación se ejecuta directamente; en producción (SQL Server,
            // relacional) el comportamiento es idéntico al anterior.
            if (!context.Database.IsRelational())
                return await operation();

            if (context.Database.CurrentTransaction != null)
                return await operation();

            await using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var result = await operation();
                await transaction.CommitAsync();
                return result;
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
       
       
    }
}
