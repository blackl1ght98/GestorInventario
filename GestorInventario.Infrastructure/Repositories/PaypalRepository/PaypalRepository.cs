using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.enums.Paypal;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;



namespace GestorInventario.Infrastructure.Repositories.PaypalRepository
{
    public class PaypalRepository : IPaypalRepository
    {
        private readonly GestorInventarioContext _context;    
        public PaypalRepository(GestorInventarioContext context)
        {
            _context = context;          
        }
        public async Task<PayPalPaymentDetails?> ObtenerDetallePagoPorIdAsync(string paymentId) =>
            await _context.PayPalPaymentDetails.ConDetallesDePago(incluirReembolsos: true)
                .FirstOrDefaultAsync(x => x.Id == paymentId);
        public async Task<List<SubscriptionDetails>> ObtenerSuscripcionesActivasAsync(string planId)
        {
            return await _context.SubscriptionDetails
                .Where(s => s.PlanId == planId && s.Status != EstadoSuscripcion.CANCELLED.ToString())
                .ToListAsync();
        }
        
        public async Task<PlanDetails?> ObtenerPlanPorIdAsync(string planId) =>
            await _context.PlanDetails.FirstOrDefaultAsync(p => p.PaypalPlanId == planId);

       
        public IQueryable<PlanDetails> ObtenerPlanes()
        {
            return _context.PlanDetails
                           .OrderBy(s => s.PaypalPlanId)
                           .AsQueryable();
        }

        public IQueryable<LogRembolso> ObtenerRembolsos()
        {
            return _context.LogRembolso.OrderBy(l=>l.FechaCreacion).AsQueryable();
        }

        public async Task<LogRembolso?> ObtenerLogRembolsoAsync(int pedidoId)
        {
            return await _context.LogRembolso.FirstOrDefaultAsync(x=>x.PedidoId==pedidoId);
        }
        public async Task<List<UserSubscription>> ObtenerUsuariosSuscritosAlPlanAsync(string planId)
        {
            return await _context.UserSubscription
                .Where(us => us.PaypalPlanId == planId)
                .ToListAsync();
        }

        /// <summary>
        /// Cuenta usuarios distintos con suscripción no cancelada por plan (PaypalPlanId).
        /// Un usuario suscrito a varios planes se cuenta una vez en cada plan.
        /// </summary>
        public async Task<Dictionary<string, int>> ObtenerConteoUsuariosSuscritosPorPlanAsync()
        {
            var filas = await _context.UserSubscription
                .Where(us => us.PaypalPlanId != null &&
                             us.Subscription.Status != EstadoSuscripcion.CANCELLED.ToString())
                .Select(us => new { us.PaypalPlanId, us.UserId, us.SubscriptionId })
                .ToListAsync();

            return filas
                .GroupBy(x => x.PaypalPlanId!)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.UserId?.ToString() ?? x.SubscriptionId).Distinct().Count());
        }
        public IQueryable<SubscriptionDetails> ObtenerSubscripciones()
        {
            return _context.SubscriptionDetails
                           .OrderBy(s => s.SubscriptionId)     
                           .AsQueryable();
        }
        public  IQueryable<UserSubscription> ObtenerSubscripcionesUsuario(int usuarioId)
        {
            var queryable = _context.UserSubscription.Include(x=>x.Subscription)
                   .Include(x => x.User)
                   .Where(x => x.UserId == usuarioId);
            return queryable;
        }
        public async Task<LogRembolso?> ObtenerRembolsoPorNumeroPedidoAsync(string numeroPedido) => await _context.LogRembolso.FirstOrDefaultAsync(x => x.NumeroPedido == numeroPedido);
        public async Task<SubscriptionDetails?> ObtenerSubscriptionIdAsync(string subscriptionId) => await _context.SubscriptionDetails.FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId);
        public async Task<UserSubscription?> ObtenerSuscripcionUsuarioAsync(int userId, string subscriptionId) => await _context.UserSubscription.FirstOrDefaultAsync(us => us.UserId == userId && us.SubscriptionId == subscriptionId);

        public async Task<OperationResult<PlanDetails>> AgregarPlanAsync(PlanDetails plan)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(plan);
                return OperationResult<PlanDetails>.Ok();
            });
        }


        public async Task<OperationResult<PlanDetails>> ActualizarPlanAsync(PlanDetails plan)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.UpdateEntityAsync(plan);
                return OperationResult<PlanDetails>.Ok();
            });
        }


        public async Task<OperationResult<LogRembolso>> AgregarRembolsoAsync(LogRembolso rembolso)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(rembolso);
                return OperationResult<LogRembolso>.Ok();
            });
        }


        public async Task<OperationResult<LogRembolso>> ActualizarRembolsoAsync(LogRembolso rembolso)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.UpdateEntityAsync(rembolso);
                return OperationResult<LogRembolso>.Ok();
            });
        }


        public async Task<OperationResult<SubscriptionDetails>> AgregarDetallesSubscripcionAsync(
            SubscriptionDetails subscripcion)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(subscripcion);
                return OperationResult<SubscriptionDetails>.Ok();
            });
        }


        public async Task<OperationResult<SubscriptionDetails>> ActualizarDetallesSubscripcionAsync(
            SubscriptionDetails subscripcion)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.UpdateEntityAsync(subscripcion);
                return OperationResult<SubscriptionDetails>.Ok();
            });
        }


        public async Task<OperationResult<UserSubscription>> AgregarSubscripcionUsuarioAsync(
            UserSubscription subscripcion)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(subscripcion);
                return OperationResult<UserSubscription>.Ok();
            });
        }
           
       
        
        // Método para crear la lista de categorías a partir de la enumeración
        public List<string> ObtenerCategorias()
        {
            return Enum.GetNames(typeof(Category)).ToList();
        }
     
     

    }

}