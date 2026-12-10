// AJAX-редактор пака: добавление/удаление вопросов, публикация.
// Частичное обновление DOM без перезагрузки страницы.
(function () {
    'use strict';
    const Q = window.QuizLive;
    const form = document.getElementById('add-question-form');
    if (!form) return;
    const packId = form.getAttribute('data-pack-id');
    const list = document.getElementById('questions-list');
    const countEl = document.getElementById('questions-count');
    const emptyEl = document.getElementById('no-questions');

    function setCount(n) {
        countEl.textContent = n;
        emptyEl.hidden = n !== 0;
    }

    function buildQuestionNode(q) {
        const item = Q.el('div', 'question-item');
        item.setAttribute('data-question-id', q.id);
        const head = Q.el('div', 'question-head');
        head.appendChild(Q.el('strong', null, q.text));
        head.appendChild(Q.el('span', 'badge', q.points + ' очков'));
        const del = Q.el('button', 'btn btn-danger btn-sm delete-question', 'Удалить');
        del.type = 'button';
        del.setAttribute('data-question-id', q.id);
        head.appendChild(del);
        item.appendChild(head);
        const ul = Q.el('ul', 'answer-list');
        q.answers.forEach(function (a) {
            ul.appendChild(Q.el('li', a.isCorrect ? 'answer-correct' : '', a.text + (a.isCorrect ? ' ✓' : '')));
        });
        item.appendChild(ul);
        return item;
    }

    // ── Добавление вопроса (AJAX-изменение БД) ──
    form.addEventListener('submit', async function (e) {
        e.preventDefault();
        const text = document.getElementById('q-text').value.trim();
        const points = parseInt(document.getElementById('q-points').value, 10);
        const correctIndex = parseInt(form.querySelector('input[name="correct-answer"]:checked').value, 10);
        const answers = Array.from(form.querySelectorAll('.answer-text')).map(function (input, i) {
            return { text: input.value.trim(), isCorrect: i === correctIndex };
        });
        try {
            const data = await Q.post('/Packs/Edit/' + packId + '?handler=AddQuestion', { text: text, points: points, answers: answers });
            list.appendChild(buildQuestionNode(data.question));
            setCount(list.querySelectorAll('.question-item').length);
            form.reset();
            form.querySelector('input[name="correct-answer"][value="0"]').checked = true;
            document.getElementById('q-points').value = 100;
            Q.toast('Вопрос добавлен', 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });

    // ── Удаление вопроса (делегирование событий) ──
    list.addEventListener('click', async function (e) {
        const btn = e.target.closest('.delete-question');
        if (!btn) return;
        const questionId = parseInt(btn.getAttribute('data-question-id'), 10);
        if (!window.confirm('Удалить вопрос вместе с вариантами ответа?')) return;
        try {
            await Q.post('/Packs/Edit/' + packId + '?handler=DeleteQuestion', { id: questionId });
            const node = list.querySelector('.question-item[data-question-id="' + questionId + '"]');
            if (node) node.remove();
            setCount(list.querySelectorAll('.question-item').length);
            Q.toast('Вопрос удалён', 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });

    // ── Публикация пака (право Author/Admin, иначе 403 с сообщением) ──
    const toggle = document.getElementById('toggle-public');
    toggle.addEventListener('click', async function () {
        try {
            const data = await Q.post('/Packs/Edit/' + packId + '?handler=TogglePublic');
            const status = document.getElementById('pack-status');
            status.textContent = data.isPublic ? 'Публичный' : 'Приватный';
            toggle.textContent = data.isPublic ? 'Сделать приватным' : 'Опубликовать';
            toggle.className = 'btn btn-sm ' + (data.isPublic ? 'btn-ghost' : 'btn-accent');
            Q.toast(data.isPublic ? 'Пак опубликован' : 'Пак скрыт', 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });
})();
