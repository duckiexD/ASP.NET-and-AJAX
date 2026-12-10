// QuizLive — общий JS: AJAX с антифоргери-токеном, тосты, рендер игровых списков.
// Никаких инлайн-скриптов: CSP script-src 'self'.
window.QuizLive = (function () {
    'use strict';

    const csrfMeta = document.querySelector('meta[name="csrf-token"]');
    const csrfToken = csrfMeta ? csrfMeta.content : '';

    // ── Тосты (обработка ошибок AJAX: пользователь всегда видит сообщение) ──
    function toast(message, type) {
        const container = document.getElementById('toast-container');
        if (!container) { alert(message); return; }
        const el = document.createElement('div');
        el.className = 'toast' + (type ? ' toast-' + type : '');
        el.textContent = message;
        container.appendChild(el);
        setTimeout(function () { el.remove(); }, 5000);
    }

    // ── AJAX POST/JSON с заголовком X-CSRF-TOKEN (требование блока AJAX) ──
    async function post(url, body) {
        const headers = { 'X-CSRF-TOKEN': csrfToken };
        if (body !== undefined) headers['Content-Type'] = 'application/json';
        const res = await fetch(url, {
            method: 'POST',
            headers: headers,
            body: body === undefined ? undefined : JSON.stringify(body)
        });
        if (!res.ok) {
            let message = null;
            try {
                const data = await res.json();
                message = data.message || data.title || (data.errors ? JSON.stringify(data.errors) : null);
            } catch (e) { /* тело не JSON */ }
            if (res.status === 401) message = message || 'Сессия истекла — войдите снова (401)';
            else if (res.status === 403) message = message || 'Недостаточно прав (403)';
            else if (res.status === 400) message = message || 'Некорректный запрос (400)';
            throw new Error(message || ('Ошибка запроса: ' + res.status));
        }
        const ct = res.headers.get('content-type') || '';
        return ct.indexOf('application/json') !== -1 ? res.json() : null;
    }

    // ── Подтверждение для форм с data-confirm ──
    document.addEventListener('submit', function (e) {
        const form = e.target.closest ? e.target.closest('form[data-confirm]') : null;
        if (form && !window.confirm(form.getAttribute('data-confirm'))) e.preventDefault();
    });

    // ── Безопасный рендер (textContent — защита от XSS на клиенте) ──
    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function renderPlayers(container, players) {
        container.textContent = '';
        (players || []).forEach(function (p) {
            const chip = el('span', 'player-chip nick nick-' + (p.color || 'default') + (p.isHost ? ' chip-host' : ''), p.nickname + (p.isHost ? ' 👑' : ''));
            container.appendChild(chip);
        });
    }

    function renderScores(listEl, scores, myNickname) {
        listEl.textContent = '';
        (scores || []).forEach(function (s) {
            const li = el('li', s.nickname === myNickname ? 'score-me' : '');
            li.appendChild(el('span', 'nick nick-' + (s.color || 'default'), s.nickname));
            li.appendChild(el('span', 'score-value', s.score + ' очк.'));
            listEl.appendChild(li);
        });
    }

    function renderPodium(container, scores) {
        container.textContent = '';
        const top = (scores || []).slice(0, 3);
        // визуальный порядок: 2-е место, 1-е, 3-е
        const order = [top[1], top[0], top[2]];
        const places = [2, 1, 3];
        order.forEach(function (s, i) {
            if (!s) return;
            const place = places[i];
            const wrap = el('div', 'podium-place podium-' + place);
            wrap.appendChild(el('div', 'podium-name nick nick-' + (s.color || 'default'), s.nickname));
            wrap.appendChild(el('div', 'podium-score', s.score + ' очк.'));
            wrap.appendChild(el('div', 'podium-block', String(place)));
            container.appendChild(wrap);
        });
    }

    return { post: post, toast: toast, el: el, renderPlayers: renderPlayers, renderScores: renderScores, renderPodium: renderPodium, csrfToken: csrfToken };
})();
