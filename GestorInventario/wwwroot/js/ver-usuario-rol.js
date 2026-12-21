document.addEventListener("DOMContentLoaded", function () {
    const modalEl = document.getElementById("changeRoleModal");
    const confirmBtn = document.getElementById("confirmChangeRoleBtn");
    const roleSelect = document.getElementById("roleSelect");
    const loadingMessage = document.getElementById("loadingMessage");
    const errorMessage = document.getElementById("changeRoleError");

    // Si la página no incluye el modal, no hay nada que enganchar.
    if (!modalEl || !confirmBtn || !roleSelect || !loadingMessage) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    let userId;

    function mostrarError(mensaje) {
        if (!errorMessage) return;
        errorMessage.textContent = mensaje;
        errorMessage.classList.remove("d-none");
    }

    function limpiarEstado() {
        if (errorMessage) errorMessage.classList.add("d-none");
        loadingMessage.classList.add("d-none");
        confirmBtn.disabled = false;
    }

    // Abrir el modal al hacer clic en "Cambiar Rol"
    document.querySelectorAll(".change-role-button").forEach(function (button) {
        button.addEventListener("click", function (event) {
            event.preventDefault();
            userId = button.dataset.userId;
            limpiarEstado();
            modal.show();
        });
    });

    // Confirmar el cambio de rol
    confirmBtn.addEventListener("click", async function () {
        confirmBtn.disabled = true;
        loadingMessage.classList.remove("d-none");
        if (errorMessage) errorMessage.classList.add("d-none");

        const tokenElement = document.querySelector('meta[name="csrf-token"]');
        if (!tokenElement) {
            mostrarError("No se encontró el token de seguridad.");
            loadingMessage.classList.add("d-none");
            confirmBtn.disabled = false;
            return;
        }

        try {
            const response = await fetch("/Role/CambiarRol", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": tokenElement.getAttribute("content")
                },
                body: JSON.stringify({ id: parseInt(userId), rolId: parseInt(roleSelect.value) })
            });

            const data = await response.json();
            if (!response.ok || !data.success) {
                throw new Error(data.errorMessage || "El servidor ha tardado en responder, por favor intenta de nuevo");
            }

            modal.hide();
            location.reload();
        } catch (error) {
            console.error("Error al procesar la solicitud:", error);
            mostrarError(error.message || "Error al procesar la solicitud");
            loadingMessage.classList.add("d-none");
            confirmBtn.disabled = false;
        }
    });
});
