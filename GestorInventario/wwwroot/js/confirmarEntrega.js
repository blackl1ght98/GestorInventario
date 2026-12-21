document.addEventListener('DOMContentLoaded', function () {
    const modalEl = document.getElementById('confirmEntregaModal');
    const resultBox = document.getElementById('entregaResult');
    const confirmBtn = document.getElementById('confirmEntregaBtn');

    if (!modalEl || !resultBox || !confirmBtn) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    let pedidoId, currentButton;

    function resetBtn() {
        confirmBtn.disabled = false;
        confirmBtn.textContent = 'Confirmar';
    }

    document.querySelectorAll('.entrega-btn').forEach(function (btn) {
        btn.addEventListener('click', function () {
            pedidoId = btn.dataset.pedidoId;
            currentButton = btn;

            // Reset estado del modal
            resultBox.className = 'alert d-none';
            resultBox.textContent = '';
            resetBtn();

            modal.show();
        });
    });

    confirmBtn.addEventListener('click', async function () {
        confirmBtn.disabled = true;
        confirmBtn.textContent = 'Procesando...';

        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            resultBox.className = 'alert alert-danger mt-3';
            resultBox.textContent = 'No se encontró el token de seguridad.';
            resetBtn();
            return;
        }

        try {
            const response = await fetch(
                `/Pedidos/ConfirmarEntrega?pedidoId=${encodeURIComponent(pedidoId)}`, {
                    method: 'POST',
                    headers: {
                        'RequestVerificationToken': tokenElement.getAttribute('content')
                    }
                });

            // Intentamos leer el JSON devuelto por el servidor (sea OK o error)
            let data = {};
            try {
                data = await response.json();
            } catch {
                // Por si la respuesta no viene en formato JSON
            }

            if (!response.ok) {
                throw new Error(data.errorMessage || data.message || 'Error al confirmar el pedido');
            }

            // Éxito
            resultBox.className = 'alert alert-success mt-3';
            resultBox.textContent = '✔️ Pedido confirmado con éxito';

            currentButton.disabled = true;
            currentButton.classList.replace('btn-outline-warning', 'btn-outline-secondary');
            currentButton.textContent = 'Confirmado';

            setTimeout(function () {
                modal.hide();
                location.reload();
            }, 1200);

        } catch (error) {
            // Error: se muestra el mensaje del backend y el botón vuelve a "Confirmar"
            resultBox.className = 'alert alert-danger mt-3';
            resultBox.textContent = `❌ ${error.message || 'Error al confirmar el pedido'}`;
            resetBtn();
        }
    });
});
