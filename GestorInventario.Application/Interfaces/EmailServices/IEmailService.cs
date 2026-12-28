using GestorInventario.Application.DTOS.Email;
using GestorInventario.Application.DTOS.Producto;
using GestorInventario.Shared.Utilities;

namespace GestorInventario.Application.Interfaces.EmailServices
{
    public interface IEmailService
    {
        Task<OperationResult<string>> SendRegisterEmailAsync(EmailDto userDataRegister, int usuarioId);
        Task<OperationResult<string>> SendPasswordResetEmailAsync(EmailDto userDataResetPassword, int usuarioId);
        Task<OperationResult<string>> SendLowStockEmailAsync(EmailDto correo, LowStockEmailData producto);

        Task<OperationResult<string>> EnviarEmailSolicitudRembolsoAsync(EmailReembolsoAprobadoDto correo);
        Task<OperationResult<string>> EnviarNotificacionRembolsoAsync(EmailReembolsoAprobadoDto correo);
        Task<OperationResult<string>> SendInvoiceEmailAsync(EmailDto correo, string id);
        Task<OperationResult<string>> SendMfaCodeEmailAsync(string correo, string codigo);
        Task<OperationResult<string>> SendConfirmEmailAsync(EmailDto userDataRegister, int usuarioId);

    }
}
