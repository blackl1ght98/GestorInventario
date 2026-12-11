// Validación de fortaleza de contraseña en tiempo real
document.addEventListener('DOMContentLoaded', function () {
    const passwordInput = document.getElementById('passwordActual');
    const strengthBar = document.getElementById('password-strength-bar');
    const strengthText = document.getElementById('password-strength-text');

    if (passwordInput && strengthBar && strengthText) {
        const iconLength = document.getElementById('req-length').querySelector('i');
        const iconUpper = document.getElementById('req-uppercase').querySelector('i');
        const iconLower = document.getElementById('req-lowercase').querySelector('i');
        const iconNumber = document.getElementById('req-number').querySelector('i');
        const iconSpecial = document.getElementById('req-special').querySelector('i');
        const textLength = document.getElementById('req-length').querySelector('small');
        const textUpper = document.getElementById('req-uppercase').querySelector('small');
        const textLower = document.getElementById('req-lowercase').querySelector('small');
        const textNumber = document.getElementById('req-number').querySelector('small');
        const textSpecial = document.getElementById('req-special').querySelector('small');

        passwordInput.addEventListener('input', function () {
            const password = passwordInput.value;
            const strength = calcularFortaleza(password);

            strengthBar.style.width = strength.porcentaje + '%';
            strengthBar.className = 'progress-bar';
            strengthBar.classList.add(strength.clase);

            strengthText.textContent = strength.texto;
            strengthText.className = strength.clase;

            // Actualizar iconos de criterios
            actualizarCriterio(iconLength, textLength, password.length >= 8);
            actualizarCriterio(iconUpper, textUpper, /[A-Z]/.test(password));
            actualizarCriterio(iconLower, textLower, /[a-z]/.test(password));
            actualizarCriterio(iconNumber, textNumber, /[0-9]/.test(password));
            actualizarCriterio(iconSpecial, textSpecial, /[^A-Za-z0-9]/.test(password));
        });

        function actualizarCriterio(icono, texto, cumplido) {
            if (cumplido) {
                icono.className = 'bi bi-check-circle-fill';
                icono.style.color = '#198754';
                texto.style.color = '#198754';
                texto.style.fontWeight = '500';
            } else {
                icono.className = 'bi bi-circle-fill';
                icono.style.color = '#6c757d';
                texto.style.color = '#6c757d';
                texto.style.fontWeight = '400';
            }
        }

        function calcularFortaleza(password) {
            if (!password) {
                return {porcentaje: 0, clase: '', texto: 'Ingrese contraseña'};
            }

            let puntaje = 0;

            if (password.length >= 8) puntaje += 25;
            if (password.length >= 12) puntaje += 10;

            if (/[A-Z]/.test(password)) puntaje += 15;
            if (/[a-z]/.test(password)) puntaje += 15;
            if (/[0-9]/.test(password)) puntaje += 15;
            if (/[^A-Za-z0-9]/.test(password)) puntaje += 20;

            // Limitar a 100
            puntaje = Math.min(puntaje, 100);

            if (puntaje < 25) {
                return {porcentaje: 20, clase: 'bg-danger', texto: 'Muy débil'};
            } else if (puntaje < 50) {
                return {porcentaje: 40, clase: 'bg-warning', texto: 'Débil'};
            } else if (puntaje < 75) {
                return {porcentaje: 70, clase: 'bg-info', texto: 'Media'};
            } else if (puntaje < 90) {
                return {porcentaje: 90, clase: 'bg-success', texto: 'Buena'};
            } else {
                return {porcentaje: 100, clase: 'bg-success', texto: 'Excelente'};
            }
        }
    }
});

