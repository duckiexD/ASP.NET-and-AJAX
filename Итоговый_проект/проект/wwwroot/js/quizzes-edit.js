// AJAX-сборка квиза из паков: добавить / убрать / порядок. Частичный DOM-апдейт.
(function () {
    'use strict';
    const Q = window.QuizLive;
    const assembly = document.getElementById('quiz-assembly');
    if (!assembly) return;
    const quizId = assembly.getAttribute('data-quiz-id');
    const selectedEl = document.getElementById('selected-packs');
    const availableEl = document.getElementById('available-packs');
    const emptyQuiz = document.getElementById('empty-quiz');
    const noAvailable = document.getElementById('no-available');

    function renderSelected(items) {
        selectedEl.textContent = '';
        items.forEach(function (p) {
            const li = Q.el('li');
            li.setAttribute('data-pack-id', p.packId);
            li.appendChild(Q.el('strong', null, p.title));
            li.appendChild(Q.el('span', 'muted', ' · ' + p.questionCount + ' вопр.'));
            const row = Q.el('span', 'btn-row');
            [['up', '↑'], ['down', '↓']].forEach(function (pair) {
                const btn = Q.el('button', 'btn btn-sm btn-ghost move-pack', pair[1]);
                btn.type = 'button';
                btn.setAttribute('data-pack-id', p.packId);
                btn.setAttribute('data-direction', pair[0]);
                row.appendChild(btn);
            });
            const rm = Q.el('button', 'btn btn-sm btn-danger remove-pack', 'Убрать');
            rm.type = 'button';
            rm.setAttribute('data-pack-id', p.packId);
            row.appendChild(rm);
            li.appendChild(row);
            selectedEl.appendChild(li);
        });
        emptyQuiz.hidden = items.length !== 0;
    }

    function renderAvailable(items) {
        availableEl.textContent = '';
        items.forEach(function (p) {
            const card = Q.el('article', 'card pack-card-mini');
            card.setAttribute('data-pack-id', p.packId);
            card.appendChild(Q.el('strong', null, p.title));
            card.appendChild(Q.el('p', 'muted', p.author + ' · ' + p.questionCount + ' вопр. ' + (p.isPublic ? '· публичный' : '· ваш')));
            const btn = Q.el('button', 'btn btn-sm btn-accent add-pack', 'Добавить в квиз');
            btn.type = 'button';
            btn.setAttribute('data-pack-id', p.packId);
            card.appendChild(btn);
            availableEl.appendChild(card);
        });
        noAvailable.hidden = items.length !== 0;
    }

    async function call(handler, body) {
        try {
            const data = await Q.post('/Quizzes/Edit/' + quizId + '?handler=' + handler, body);
            if (data.selected) renderSelected(data.selected);
            if (data.available) renderAvailable(data.available);
            return true;
        } catch (err) {
            Q.toast(err.message, 'error');
            return false;
        }
    }

    availableEl.addEventListener('click', function (e) {
        const btn = e.target.closest('.add-pack');
        if (!btn) return;
        call('AddPack', { packId: parseInt(btn.getAttribute('data-pack-id'), 10) })
            .then(function (ok) { if (ok) Q.toast('Пак добавлен в квиз', 'success'); });
    });

    selectedEl.addEventListener('click', function (e) {
        const rm = e.target.closest('.remove-pack');
        if (rm) {
            call('RemovePack', { packId: parseInt(rm.getAttribute('data-pack-id'), 10) })
                .then(function (ok) { if (ok) Q.toast('Пак убран из квиза', 'success'); });
            return;
        }
        const mv = e.target.closest('.move-pack');
        if (mv) {
            call('MovePack', {
                packId: parseInt(mv.getAttribute('data-pack-id'), 10),
                direction: mv.getAttribute('data-direction')
            });
        }
    });
})();
