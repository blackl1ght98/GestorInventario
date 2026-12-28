document.addEventListener('DOMContentLoaded', function () {
    const modalEl = document.getElementById('confirmRefundModal');
    const confirmBtn = document.getElementById('confirmRefundBtn');
    const refundReasonSelect = document.getElementById('refundReason');
    const otherReasonContainer = document.getElementById('otherReasonContainer');
    const otherReasonInput = document.getElementById('otherReason');
    const errorBox = document.getElementById('refundError');

    if (!modalEl || !confirmBtn || !refundReasonSelect || !otherReasonContainer || !otherReasonInput) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    let currentDetalleId, currentCurrency, currentButton, currentPedidoId, currentPaymentId;

    function mostrarError(mensaje) {
        if (!errorBox) return;
        errorBox.textContent = mensaje;
        errorBox.classList.remove('d-none');
    }

    function limpiarFormulario() {
        refundReasonSelect.value = '';
        otherReasonContainer.style.display = 'none';
        otherReasonInput.value = '';
        otherReasonInput.removeAttribute('required');
        if (errorBox) errorBox.classList.add('d-none');
        confirmBtn.disabled = false;
        confirmBtn.innerHTML = '<i class="bi bi-arrow-counterclockwise me-2"></i>Confirmar Reembolso';
    }

    // Mostrar/ocultar campo "Otro" según selección
    refundReasonSelect.addEventListener('change', function () {
        const esOtro = this.value === 'Otro';
        otherReasonContainer.style.display = esOtro ? 'block' : 'none';

        if (esOtro) {
            otherReasonInput.setAttribute('required', 'required');
        } else {
            otherReasonInput.removeAttribute('required');
            otherReasonInput.value = '';
        }
    });

    // Evento para todos los botones de reembolso
    document.querySelectorAll('.refund-btn').forEach(function (btn) {
        btn.addEventListener('click', function () {
            currentDetalleId = this.dataset.detalleId;
            currentCurrency = this.dataset.currency;
            currentPedidoId = this.dataset.pedidoId;
            currentPaymentId = this.dataset.paymentId;
            currentButton = this;
            limpiarFormulario();
        });
    });

    // Al cerrar el modal (por cualquier vía) se deja el formulario limpio.
    modalEl.addEventListener('hidden.bs.modal', limpiarFormulario);

    // Confirmación del modal
    confirmBtn.addEventListener('click', async function () {
        const refundReason = refundReasonSelect.value;
        const otherReason = otherReasonInput.value.trim();

        if (!refundReason) {
            mostrarError('Por favor, selecciona un motivo para el reembolso.');
            return;
        }
        if (refundReason === 'Otro' && !otherReason) {
            mostrarError('Por favor, especifica el motivo en el campo de texto.');
            otherReasonInput.focus();
            return;
        }

        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            mostrarError('No se encontró el token de seguridad.');
            return;
        }

        const finalReason = refundReason === 'Otro' ? otherReason : refundReason;

        confirmBtn.disabled = true;
        confirmBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Procesando...';

        try {
            const response = await fetch('/Rembolso/RefundPartial', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': tokenElement.getAttribute('content')
                },
                body: JSON.stringify({
                    DetalleId: currentDetalleId,
                    currency: currentCurrency,
                    motivo: finalReason
                })
            });

            const result = await response.json();
            if (!response.ok || !result.success) {
                throw new Error(result.message || 'Error al procesar el reembolso');
            }

            modal.hide();
            currentButton.disabled = true;
            currentButton.classList.replace('btn-outline-warning', 'btn-outline-secondary');
            currentButton.textContent = 'Reembolsado';

            // Sincronizar solo si la vista expone el paymentId.
            if (currentPaymentId) {
                const syncResponse = await fetch(
                    `/Payment/SincronizarJs?paymentId=${encodeURIComponent(currentPaymentId)}&pedidoId=${encodeURIComponent(currentPedidoId)}`,
                    { method: 'GET' });

                if (!syncResponse.ok) {
                    console.warn('El reembolso se realizó, pero la sincronización falló.');
                }
            }
        } catch (error) {
            // No se oculta el modal: el usuario conserva el contexto para reintentar.
            mostrarError(error.message);
            confirmBtn.disabled = false;
            confirmBtn.innerHTML = '<i class="bi bi-arrow-counterclockwise me-2"></i>Confirmar Reembolso';
        }
    });
});
