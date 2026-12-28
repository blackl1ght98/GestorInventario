document.addEventListener('DOMContentLoaded', function () {
    var counterEl = document.getElementById('counter');
    if (!counterEl) return;

    // La URL la decide la vista (data-redirect); el literal es solo el respaldo.
    var redirectUrl = counterEl.dataset.redirect || '/Productos';

    var counter = 5;
    var interval = setInterval(function () {
        counter--;
        if (counter >= 0) {
            counterEl.textContent = counter;
        }
        if (counter === 0) {
            window.location.href = redirectUrl;
            clearInterval(interval);
        }
    }, 1000);
});
