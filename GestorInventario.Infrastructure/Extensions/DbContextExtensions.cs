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

        /// <summary>Escribe dentro de la transacción y devuelve la entidad como OperationResult.</summary>
        public static Task<OperationResult<T>> ExecuteWriteAsync<T>(
            this DbContext context, Func<Task> write, T result) =>
            context.ExecuteInTransactionAsync(async () =>
            {
                await write();
                return OperationResult<T>.Ok(result);
            });

        /// <summary>Igual que ExecuteWriteAsync pero con mensaje personalizado.</summary>
        public static Task<OperationResult<T>> ExecuteWriteAsync<T>(
            this DbContext context, Func<Task> write, T result, string message) =>
            context.ExecuteInTransactionAsync(async () =>
            {
                await write();
                return OperationResult<T>.Ok(result, message);
            });

        /// <summary>Escribe dentro de la transacción y devuelve solo el mensaje de confirmación.</summary>
        public static Task<OperationResult<T>> ExecuteWriteMessageAsync<T>(
            this DbContext context, Func<Task> write, string message) =>
            context.ExecuteInTransactionAsync(async () =>
            {
                await write();
                return OperationResult<T>.Ok(message);
            });

        /// <summary>Busca por clave, aplica una acción y devuelve Fail si no existe.</summary>
        public static async Task<OperationResult<string>> ExecuteFindAndUpdateAsync<T>(
            this DbContext context, object[] keyValues, Func<T, Task> action, string okMessage)
            where T : class
        {
            return await context.ExecuteInTransactionAsync(async () =>
            {
                var entity = await context.Set<T>().FindAsync(keyValues);
                if (entity is null)
                    return OperationResult<string>.Fail();

                await action(entity);
                return OperationResult<string>.Ok(okMessage);
            });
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

                return true; // Devuelve el bool que espera ExecuteInTransactionAsync<TResult>
            });
        }
        public static async Task<TResult> ExecuteInTransactionAsync<TResult>(this DbContext context, Func<Task<TResult>> operation)
        {
           
            if (context.Database.IsRelational() && context.Database.CurrentTransaction != null)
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
        public static async Task DeleteRangeEntityAsync<T>(this DbContext context, IEnumerable<T> entities) where T : class
        {
            context.Set<T>().RemoveRange(entities);
           await context.SaveChangesAsync();
        }   
       
    }
}
