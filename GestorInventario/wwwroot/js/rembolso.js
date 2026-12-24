/**
 * - Script encargado de realizar el rembolso
 */
document.addEventListener('DOMContentLoaded', () => {

    const modalEl = document.getElementById('confirmRefundTotalModal');
    if (!modalEl) return;
    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);

    const resultBox = document.getElementById('refundResult');
    const confirmBtn = document.getElementById('confirmRefundTotalBtn');

    let pedidoId, currency, currentButton, paymentId;

    document.querySelectorAll('.refund-total-btn').forEach(btn => {
        btn.addEventListener('click', () => {
            pedidoId = btn.dataset.pedidoId;
            currency = btn.dataset.currency;
            paymentId = btn.dataset.paymentId;
            currentButton = btn;

            // Reset estado del modal
            resultBox.className = 'alert d-none';
            resultBox.textContent = '';
            confirmBtn.disabled = false;
            confirmBtn.textContent = 'Confirmar reembolso';

            modal.show();
        });
    });

    confirmBtn.addEventListener('click', async () => {
        confirmBtn.disabled = true;
        confirmBtn.textContent = 'Procesando...';

        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            console.error("Error: No se encontró el token CSRF");
            resultBox.className = 'alert alert-danger mt-3';
            resultBox.textContent = '❌ No se pudo encontrar el token de seguridad.';
            confirmBtn.disabled = false;
            confirmBtn.textContent = 'Confirmar reembolso';
            return;
        }
        const token = tokenElement.getAttribute("content");

        try {
            const response = await fetch('/Rembolso/RefundSale', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({
                    PedidoId: pedidoId,
                    Currency: currency
                })
            });

            // 1. Intentamos leer el JSON devuelto por el servidor (sea OK o error)
            let data = {};
            try {
                data = await response.json();
            } catch {
             throw new Error(data.errorMessage);
            }

            // 2. Si la respuesta no es OK (ej. 400 Bad Request o 500)
            if (!response.ok) {
                // Buscamos errorMessage o message, o ponemos un texto por defecto
                const errorMsg = data.errorMessage || data.message || 'Error al realizar el reembolso';
                throw new Error(errorMsg);
            }

            // 3. Reembolso OK -> encadenamos la sincronización solo si hay paymentId
            //    (la vista de reembolsos no lo expone; un reembolso no lo modifica).
            if (paymentId) {
                const syncResponse = await fetch(`/Payment/SincronizarJs?paymentId=${paymentId}&pedidoId=${pedidoId}`, {
                    method: 'GET'
                });

                if (!syncResponse.ok) {
                    console.warn('El reembolso se realizó, pero la sincronización falló.');
                }
            }

            // ✅ ÉXITO
            resultBox.className = 'alert alert-success mt-3';
            resultBox.textContent = '✔️ Reembolso realizado con éxito';
            currentButton.disabled = true;
            currentButton.classList.replace('btn-outline-warning', 'btn-outline-secondary');
            currentButton.textContent = 'Reembolsado';

            setTimeout(() => {
                modal.hide();
                location.reload();
            }, 1200);

        } catch (error) {
            resultBox.className = 'alert alert-danger mt-3';
            resultBox.textContent = `❌ ${error.message || 'Error al realizar el reembolso'}`;
            confirmBtn.disabled = false;
            confirmBtn.textContent = 'Confirmar reembolso';
        }
    });
});