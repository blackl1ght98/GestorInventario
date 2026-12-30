document.addEventListener("DOMContentLoaded", function () {
    const modalEl = document.getElementById("reasignarModal");
    const confirmBtn = document.getElementById("confirmarReasignacion");
    const contenido = document.getElementById("contenidoModal");
    const nombreUsuario = document.getElementById("nombreUsuario");
    const feedback = document.getElementById("reasignarFeedback");

    if (!modalEl || !confirmBtn || !contenido || !nombreUsuario) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);

    function mostrarFeedback(mensaje, tipo) {
        if (!feedback) return;
        feedback.className = `alert alert-${tipo} mt-2 mb-0`;
        feedback.textContent = mensaje;
    }

    function limpiarFeedback() {
        if (!feedback) return;
        feedback.className = "alert d-none mt-2";
        feedback.textContent = "";
    }

    document.querySelectorAll(".reasignar-btn").forEach(function (btn) {
        btn.addEventListener("click", async function () {
            const userId = this.dataset.userId;

            // textContent: el nombre nunca se interpreta como HTML.
            nombreUsuario.textContent = this.dataset.userName || "";
            limpiarFeedback();
            confirmBtn.disabled = true;
            confirmBtn.dataset.userId = userId;
            contenido.innerHTML =
                '<div class="text-center text-muted py-3">' +
                '<span class="spinner-border spinner-border-sm"></span> Cargando...' +
                '</div>';

            try {
                const response = await fetch(
                    `/Proveedor/ObtenerInfoReasignacion?id=${encodeURIComponent(userId)}`);
                if (!response.ok) throw new Error(`HTTP ${response.status}`);

                const data = await response.json();
                contenido.textContent = "";

                if (!data.success) {
                    const aviso = document.createElement("div");
                    aviso.className = "alert alert-info mb-0";
                    aviso.textContent = data.message || "No se puede reasignar.";
                    contenido.appendChild(aviso);
                    confirmBtn.disabled = true;
                } else {
                    const label = document.createElement("label");
                    label.className = "form-label fw-bold";
                    label.textContent = "Reasignar proveedores a:";
                    contenido.appendChild(label);

                    const select = document.createElement("select");
                    select.id = "usuarioDestino";
                    select.className = "form-select";

                    const placeholder = document.createElement("option");
                    placeholder.value = "";
                    placeholder.textContent = "-- Selecciona un usuario --";
                    select.appendChild(placeholder);

                    (data.usuarios || []).forEach(function (u) {
                        const option = document.createElement("option");
                        option.value = u.id;
                        option.textContent = u.nombreCompleto;
                        select.appendChild(option);
                    });

                    contenido.appendChild(select);
                    confirmBtn.disabled = false;
                }
            } catch (error) {
                contenido.textContent = "";
                mostrarFeedback("Error al cargar la información: " + error.message, "danger");
            }

            modal.show();
        });
    });

    confirmBtn.addEventListener("click", async function () {
        const userId = this.dataset.userId;
        const usuarioDestino = document.getElementById("usuarioDestino")?.value;

        if (!usuarioDestino) {
            mostrarFeedback("Selecciona un usuario destino.", "warning");
            return;
        }

        confirmBtn.disabled = true;
        limpiarFeedback();

        try {
            // Token antiforgery (mismo patrón que planes.js/alta-baja-usuario.js):
            // el guard global de AntiforgeryGuardMiddleware lo exige en todo POST.
            const tokenElement = document.querySelector('meta[name="csrf-token"]');
            if (!tokenElement) {
                throw new Error("No se encontró el token de seguridad.");
            }

            const response = await fetch("/Proveedor/ReasignarProveedores", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": tokenElement.getAttribute("content")
                },
                body: JSON.stringify({
                    usuarioOrigenId: parseInt(userId, 10),
                    usuarioDestinoId: parseInt(usuarioDestino, 10)
                })
            });

            const data = await response.json();
            if (!response.ok || !data.success) {
                throw new Error(data.message || "Error al reasignar proveedores");
            }

            modal.hide();
            location.reload();
        } catch (error) {
            mostrarFeedback(error.message, "danger");
            confirmBtn.disabled = false;
        }
    });
});
