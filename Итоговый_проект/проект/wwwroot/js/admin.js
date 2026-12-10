// Админ-панель: смена ролей и модерация паков через AJAX.
(function () {
    'use strict';
    const Q = window.QuizLive;
    const usersTable = document.getElementById('users-table');
    if (!usersTable) return;

    usersTable.addEventListener('change', async function (e) {
        const select = e.target.closest('.role-select');
        if (!select) return;
        const userId = select.getAttribute('data-user-id');
        const role = select.value;
        try {
            await Q.post('/Admin?handler=SetRole', { userId: userId, role: role });
            const row = usersTable.querySelector('tr[data-user-id="' + userId + '"]');
            row.querySelector('.role-cell').textContent = '';
            row.querySelector('.role-cell').appendChild(Q.el('span', 'badge', role));
            Q.toast('Роль обновлена: ' + role, 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });

    const packsTable = document.getElementById('packs-table');
    packsTable.addEventListener('click', async function (e) {
        const btn = e.target.closest('.admin-delete-pack');
        if (!btn) return;
        if (!window.confirm('Удалить пак модерацией? Вопросы и ответы удалятся каскадно.')) return;
        const packId = parseInt(btn.getAttribute('data-pack-id'), 10);
        try {
            await Q.post('/Admin?handler=DeletePack', { id: packId });
            packsTable.querySelector('tr[data-pack-id="' + packId + '"]').remove();
            Q.toast('Пак удалён', 'success');
        } catch (err) {
            Q.toast(err.message, 'error');
        }
    });
})();
