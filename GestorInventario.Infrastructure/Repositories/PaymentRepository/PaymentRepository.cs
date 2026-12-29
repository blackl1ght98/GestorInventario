using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Domain.Models;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Extensions;
using GestorInventario.Shared.Utilities;
using Microsoft.EntityFrameworkCore;

namespace GestorInventario.Infrastructure.Repositories.PaymentRepository
{
    public class PaymentRepository:IPaymentRepository
    {
        private readonly GestorInventarioContext _context;
        public PaymentRepository(GestorInventarioContext context)
        {
            _context = context;
        }
    
        public async Task<PayPalPaymentDetails?> ObtenerDetallesPagoAsync(string id, bool incluirReembolsos = false) =>
            await _context.PayPalPaymentDetails.ConDetallesDePago(incluirReembolsos)
                .FirstOrDefaultAsync(d => d.Id == id);

        public async Task<OperationResult<PayPalPaymentDetails>> AgregarDetallePagoAsync(PayPalPaymentDetails detalle)
        {
          return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(detalle);
                return OperationResult<PayPalPaymentDetails>.Ok();
            });
        }
        

        public async Task<OperationResult<PayPalPaymentDetails>> ActualizarDetallePagoAsync(
            PayPalPaymentDetails detalle)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                _context.Entry(detalle).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                _context.Entry(detalle).State = EntityState.Detached;
                return OperationResult<PayPalPaymentDetails>.Ok();
            });
        }

        public async Task<OperationResult<PayPalPaymentItems>> AgregarPagoItemAsync(PayPalPaymentItems detalle) 
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(detalle);
                return OperationResult<PayPalPaymentItems>.Ok();
            });
            
        }


        public async Task<OperationResult<PayPalPaymentShipping>> AgregarInfoEnvioAsync(PayPalPaymentShipping detalle)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(detalle);
                return OperationResult<PayPalPaymentShipping>.Ok();
            });
        }


        public async Task<OperationResult<PayPalPaymentCaptures>> AgregarCaptureAsync(PayPalPaymentCaptures detalle)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(detalle);
                return OperationResult<PayPalPaymentCaptures>.Ok();
            });
        }


        public async Task<OperationResult<PayPalPaymentRefunds>> AgregarRefundAsync(PayPalPaymentRefunds refund)
        {
            return  await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.AddEntityAsync(refund);
                return OperationResult<PayPalPaymentRefunds>.Ok();
            });
        }
           
       
    }
}
