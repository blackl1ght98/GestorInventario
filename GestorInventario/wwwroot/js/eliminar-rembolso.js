document.addEventListener('DOMContentLoaded', function () {
    const modalEl = document.getElementById('confirmModal');
    const confirmBtn = document.getElementById('confirmActionBtn');
    const message = document.getElementById('confirmMessage');
    const loading = document.getElementById('loadingMessage');

    if (!modalEl || !confirmBtn || !message || !loading) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);

    function resetModal() {
        confirmBtn.disabled = false;
        confirmBtn.innerHTML = 'Confirmar';
        loading.classList.add('d-none');
        loading.textContent = '';
    }

    // Abrir modal al hacer clic en el botón Eliminar
    document.querySelectorAll('.user-action-button').forEach(function (button) {
        button.addEventListener('click', function (e) {
            e.preventDefault();
            const rembolsoId = button.dataset.rembolsoId;
            const actionType = button.dataset.userAction;

            if (!rembolsoId || !actionType) {
                console.error('Botón sin data-rembolso-id o data-user-action');
                return;
            }

            message.textContent =
                `¿Estás seguro de que deseas ${actionType.toLowerCase()} el reembolso con ID ${rembolsoId}?`;
            confirmBtn.dataset.rembolsoId = rembolsoId;
            confirmBtn.dataset.userAction = actionType;
            resetModal();
            modal.show();
        });
    });

    modalEl.addEventListener('hidden.bs.modal', resetModal);

    // Confirmar acción (Eliminar)
    confirmBtn.addEventListener('click', async function () {
        const rembolsoId = confirmBtn.dataset.rembolsoId;

        if (!rembolsoId) {
            loading.textContent = 'Error: ID no disponible';
            return;
        }

        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            loading.textContent = 'Error: token de seguridad no encontrado';
            return;
        }

        confirmBtn.disabled = true;
        loading.classList.remove('d-none');
        loading.textContent = 'Procesando...';

        try {
            const response = await fetch(`/Rembolso/${encodeURIComponent(rembolsoId)}`, {
                method: 'DELETE',
                headers: {
                    'RequestVerificationToken': tokenElement.getAttribute('content')
                }
            });

            const data = await response.json();
            if (!response.ok || !data.success) {
                throw new Error(data.errorMessage || 'Error al procesar la solicitud');
            }

            modal.hide();
            location.reload();
        } catch (error) {
            loading.textContent = error.message;
            confirmBtn.disabled = false;
        }
    });
});
