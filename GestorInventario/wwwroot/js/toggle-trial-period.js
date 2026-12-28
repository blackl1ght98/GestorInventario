document.addEventListener("DOMContentLoaded", function () {
    var checkbox = document.getElementById("HasTrialPeriodCheckbox");
    var trialPeriodFields = document.getElementById("trialPeriodFields");

    // Si la vista no incluye los campos de prueba, no hay nada que alternar.
    if (!checkbox || !trialPeriodFields) return;

    // Función para manejar el cambio del checkbox
    checkbox.addEventListener("change", function () {
        trialPeriodFields.style.display = checkbox.checked ? "block" : "none";
    });

    // Estado inicial: visible solo si el checkbox viene marcado.
    trialPeriodFields.style.display = checkbox.checked ? "block" : "none";
});
