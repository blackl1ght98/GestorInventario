/**
 * Script para cambiar el precio de un plan de PayPal.
 */
document.addEventListener("DOMContentLoaded", function () {
    const modalEl = document.getElementById("updatePlanPriceModal");
    const confirmBtn = document.getElementById("confirmUpdatePlanPriceBtn");
    const feedback = document.getElementById("updatePriceFeedback");

    function mostrarFeedback(mensaje, tipo) {
        if (!feedback) return;
        feedback.className = `alert alert-${tipo} mt-3 mb-0`;
        feedback.textContent = mensaje;
    }

    function limpiarFeedback() {
        if (!feedback) return;
        feedback.className = "alert d-none mt-3";
        feedback.textContent = "";
    }

    // Abrir el modal con los datos del plan seleccionado.
    document.querySelectorAll(".update-plan-price-button").forEach(function (button) {
        button.addEventListener("click", function (event) {
            event.preventDefault();

            const planId = button.getAttribute("data-plan-id");
            const currency = button.getAttribute("data-currency");
            if (!modalEl || !planId || !currency) {
                console.error("Faltan datos del plan para actualizar el precio");
                return;
            }

            // El precio de prueba solo aplica a planes con ciclo TRIAL.
            const hasTrial = button.getAttribute("data-has-trial") === "true";
            const trialContainer = document.getElementById("trialPriceContainer");
            if (trialContainer) {
                trialContainer.style.display = hasTrial ? "" : "none";
            }

            modalEl.setAttribute("data-plan-id", planId);
            modalEl.setAttribute("data-currency", currency);
            modalEl.setAttribute("data-has-trial", hasTrial ? "true" : "false");
            document.getElementById("updatePlanPricePlanId").textContent = planId;
            document.getElementById("newTrialPrice").value = "";
            document.getElementById("newRegularPrice").value = "";
            document.getElementById("currencyDisplay").value = currency;
            document.getElementById("currencySelect").value = currency;
            limpiarFeedback();

            bootstrap.Modal.getOrCreateInstance(modalEl).show();
        });
    });

    if (!confirmBtn) return;

    // Confirmar la actualización de precio del plan.
    confirmBtn.addEventListener("click", async function () {
        const trialPriceInput = document.getElementById("newTrialPrice");
        const regularPriceInput = document.getElementById("newRegularPrice");
        const currencySelect = document.getElementById("currencySelect");
        const planId = modalEl.getAttribute("data-plan-id");

        const hasTrial = modalEl.getAttribute("data-has-trial") === "true";
        // Si el plan no tiene prueba, no se envía importe trial aunque quede texto.
        const trialPrice = hasTrial && trialPriceInput.value ? parseFloat(trialPriceInput.value) : null;
        const regularPrice = parseFloat(regularPriceInput.value);
        const currency = currencySelect.value;

        // Validar precios
        if (isNaN(regularPrice) || regularPrice <= 0) {
            regularPriceInput.classList.add("is-invalid");
            return;
        }
        regularPriceInput.classList.remove("is-invalid");

        if (trialPrice !== null && (isNaN(trialPrice) || trialPrice < 0)) {
            trialPriceInput.classList.add("is-invalid");
            return;
        }
        trialPriceInput.classList.remove("is-invalid");

        if (!currency) {
            document.getElementById("currencyDisplay").classList.add("is-invalid");
            return;
        }
        document.getElementById("currencyDisplay").classList.remove("is-invalid");

        confirmBtn.disabled = true;
        confirmBtn.textContent = "Procesando...";
        limpiarFeedback();

        try {
            await actualizarPrecioPlan(planId, trialPrice, regularPrice, currency);
            bootstrap.Modal.getOrCreateInstance(modalEl).hide();
            window.location.reload();
        } catch (error) {
            // El modal se queda abierto mostrando el error para poder reintentar.
            mostrarFeedback(error.message || "Error al procesar la solicitud", "danger");
            confirmBtn.disabled = false;
            confirmBtn.textContent = "Actualizar";
        }
    });

    // Función para actualizar el precio del plan
    async function actualizarPrecioPlan(planId, trialPrice, regularPrice, currency) {
        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            throw new Error("No se encontró el token de seguridad.");
        }

        const response = await fetch('/PaypalPlan/ActualizarPrecioPlan', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': tokenElement.getAttribute("content")
            },
            body: JSON.stringify({
                planId: planId,
                trialAmount: trialPrice,
                regularAmount: regularPrice,
                currency: currency
            })
        });

        const data = await response.json().catch(() => ({}));
        if (!response.ok || !data.success) {
            throw new Error(data.errorMessage || data.message ||
                `Error al procesar la solicitud (HTTP ${response.status})`);
        }
    }
});
