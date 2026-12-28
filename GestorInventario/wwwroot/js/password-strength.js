// Indicador de fortaleza de contraseña.
// No define reglas propias: lee el JSON que renderiza Views/Shared/_PasswordPolicy.cshtml,
// generado a su vez desde GestorInventario.Shared.Security.PasswordPolicy (C#).
// Añadir o cambiar una regla en C# actualiza servidor, vista y cliente a la vez.
(function () {
    'use strict';

    function leerPolitica() {
        var nodo = document.getElementById('password-policy-data');
        if (!nodo) return null;
        try {
            return JSON.parse(nodo.textContent);
        } catch (error) {
            return null;
        }
    }

    function evaluar(password, politica) {
        var resultado = {
            length: password.length >= politica.minLength && password.length <= politica.maxLength
        };

        (politica.rules || []).forEach(function (regla) {
            resultado[regla.key] = new RegExp(regla.pattern).test(password);
        });

        return resultado;
    }

    function pintarRequisitos(contenedor, evaluacion) {
        contenedor.querySelectorAll('[data-requirement]').forEach(function (item) {
            var cumplido = !!evaluacion[item.getAttribute('data-requirement')];
            var icono = item.querySelector('i');
            var texto = item.querySelector('small');

            if (icono) {
                icono.className = cumplido ? 'bi bi-check-circle-fill' : 'bi bi-circle-fill';
                icono.style.color = cumplido ? '#198754' : '#6c757d';
            }
            if (texto) {
                texto.style.color = cumplido ? '#198754' : '#6c757d';
                texto.style.fontWeight = cumplido ? '500' : '400';
            }
        });
    }

    function calcularFortaleza(password, evaluacion, politica) {
        if (!password) {
            return { porcentaje: 0, clase: '', texto: 'Ingrese contraseña' };
        }

        var reglas = politica.rules || [];
        var cumplidas = reglas.filter(function (regla) { return evaluacion[regla.key]; }).length;
        var total = reglas.length + 1;

        var puntaje = Math.round(((cumplidas + (evaluacion.length ? 1 : 0)) / total) * 90);
        if (password.length >= politica.minLength * 2) {
            puntaje = Math.min(100, puntaje + 10);
        }

        if (puntaje < 25) return { porcentaje: 20, clase: 'bg-danger', texto: 'Muy débil' };
        if (puntaje < 50) return { porcentaje: 40, clase: 'bg-warning', texto: 'Débil' };
        if (puntaje < 75) return { porcentaje: 70, clase: 'bg-info', texto: 'Media' };
        if (puntaje < 90) return { porcentaje: 90, clase: 'bg-success', texto: 'Buena' };
        return { porcentaje: 100, clase: 'bg-success', texto: 'Excelente' };
    }

    document.addEventListener('DOMContentLoaded', function () {
        var input = document.querySelector('[data-password-policy-input]');
        var barra = document.getElementById('password-strength-bar');
        var textoFortaleza = document.getElementById('password-strength-text');
        var contenedor = document.querySelector('[data-password-requirements]');
        var politica = leerPolitica();

        if (!input || !barra || !textoFortaleza || !contenedor || !politica) return;

        if (politica.maxLength > 0) {
            input.maxLength = politica.maxLength;
        }

        input.addEventListener('input', function () {
            var password = input.value;
            var evaluacion = evaluar(password, politica);
            var fortaleza = calcularFortaleza(password, evaluacion, politica);

            barra.style.width = fortaleza.porcentaje + '%';
            barra.className = 'progress-bar';
            if (fortaleza.clase) {
                barra.classList.add(fortaleza.clase);
            }

            textoFortaleza.textContent = fortaleza.texto;
            textoFortaleza.className = fortaleza.clase || 'text-muted';

            pintarRequisitos(contenedor, evaluacion);
        });
    });
})();
