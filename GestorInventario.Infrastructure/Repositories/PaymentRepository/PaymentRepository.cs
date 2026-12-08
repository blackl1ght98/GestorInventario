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
        public readonly GestorInventarioContext _context;
     
   
        public PaymentRepository(GestorInventarioContext context)
        {
            _context = context;
          
         
        }
    
        public async Task<PayPalPaymentDetails> ObtenerDetallesPagoPorIDAsync(string pagoId) =>
            await _context.PayPalPaymentDetails.ConDetallesDePago(incluirReembolsos: false)
                .FirstOrDefaultAsync(d => d.Id == pagoId);

        public async Task<PayPalPaymentDetails> ObtenerDetallesPago(string id) =>
            await _context.PayPalPaymentDetails.ConDetallesDePago(incluirReembolsos: true)
                .FirstOrDefaultAsync(x => x.Id == id);
       
        public async Task<OperationResult<PayPalPaymentDetails>> AgregarDetallePagoAsync(PayPalPaymentDetails detalle) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(detalle), detalle);

        public async Task<OperationResult<PayPalPaymentDetails>> ActualizarDetallePagoAsync(
            PayPalPaymentDetails detalle) =>
            await _context.ExecuteWriteAsync(async () =>
            {
                _context.Entry(detalle).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                _context.Entry(detalle).State = EntityState.Detached;
            }, detalle);

        public async Task<OperationResult<PayPalPaymentItems>> AgregarPagoItemAsync(PayPalPaymentItems detalle) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(detalle), detalle);

        public async Task<OperationResult<PayPalPaymentShipping>> AgregarInfoEnvioAsync(PayPalPaymentShipping detalle) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(detalle), detalle);

        public async Task<OperationResult<PayPalPaymentCaptures>> AgregarCaptureAsync(PayPalPaymentCaptures detalle) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(detalle), detalle);

        public async Task<OperationResult<PayPalPaymentRefunds>> AgregarRefundAsync(PayPalPaymentRefunds refund) =>
            await _context.ExecuteWriteAsync(() => _context.AddEntityAsync(refund), refund);
        public async Task<OperationResult<string>> EliminarDetallesPagoAsync(PayPalPaymentDetails pago)
        {
            return await _context.ExecuteInTransactionAsync(async () =>
            {
                await _context.DeleteRangeEntityAsync(pago.PayPalPaymentItems);
                await _context.DeleteRangeEntityAsync(pago.PayPalPaymentCaptures);
                await _context.DeleteRangeEntityAsync(pago.PayPalPaymentShipping);
                await _context.DeleteRangeEntityAsync(pago.PayPalPaymentRefunds);


                return OperationResult<string>.Ok("Pedido eliminado con exito");
            });
        }
    }
}
