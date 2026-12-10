// AJAX: смена цвета ника (политика CanCustomizeProfile; Player получит 403).
(function () {
    'use strict';
    const Q = window.QuizLive;
    const palette = document.getElementById('palette');
    if (!palette) return;
    const preview = document.getElementById('nick-preview');

    palette.addEventListener('click', async function (e) {
        const swatch = e.target.closest('.swatch');
        if (!swatch) return;
        const color = swatch.getAttribute('data-color');
        try {
            await Q.post('/Profile?handler=ChangeColor', { color: color });
            preview.className = 'nick nick-' + color + ' nick-lg';
            palette.querySelectorAll('.swatch').forEach(function (s) {
                s.classList.toggle('swatch-active', s === swatch);
            });
            Q.toast('Цвет ника обновлён', 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });
})();
