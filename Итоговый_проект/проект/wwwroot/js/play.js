// Экран игрока: SignalR-клиент GameHub.
// Автопереподключение + повторный JoinRoom после восстановления связи.
(function () {
    'use strict';
    const Q = window.QuizLive;
    const root = document.getElementById('game-root');
    const roomCode = root.getAttribute('data-room');
    const myNickname = root.getAttribute('data-nickname');

    const banner = document.getElementById('connection-banner');
    const screens = {
        lobby: document.getElementById('screen-lobby'),
        question: document.getElementById('screen-question'),
        result: document.getElementById('screen-result'),
        finished: document.getElementById('screen-finished')
    };
    const lobbyPlayers = document.getElementById('lobby-players');
    const leaderboardEl = document.getElementById('leaderboard');
    const leaderboardEmpty = document.getElementById('leaderboard-empty');
    const answersEl = document.getElementById('answers');
    const timerFill = document.getElementById('timer-fill');
    const timerNum = document.getElementById('q-timer');

    let currentQuestion = null;
    let myAnswerId = null;
    let myResult = null;
    let timerInterval = null;
    let timerEndsAt = 0;

    function show(name) {
        Object.keys(screens).forEach(function (k) { screens[k].hidden = k !== name; });
    }

    function renderLeaderboard(scores) {
        Q.renderScores(leaderboardEl, scores, myNickname);
        leaderboardEmpty.hidden = (scores || []).length > 0;
    }

    function startTimer(seconds) {
        stopTimer();
        timerEndsAt = Date.now() + seconds * 1000;
        const total = seconds * 1000;
        timerInterval = setInterval(function () {
            const left = Math.max(0, timerEndsAt - Date.now());
            timerFill.style.width = (left / total * 100) + '%';
            timerNum.textContent = Math.ceil(left / 1000) + ' с';
            if (left <= 0) stopTimer();
        }, 100);
    }

    function stopTimer() {
        if (timerInterval) { clearInterval(timerInterval); timerInterval = null; }
    }

    function renderQuestion(q) {
        currentQuestion = q;
        myAnswerId = null;
        myResult = null;
        document.getElementById('q-progress').textContent = 'Вопрос ' + (q.index + 1) + ' / ' + q.total;
        document.getElementById('q-points').textContent = q.points + ' очков';
        document.getElementById('q-text').textContent = q.text;
        document.getElementById('answer-status').textContent = 'Выберите ответ…';
        answersEl.textContent = '';
        q.answers.forEach(function (a, i) {
            const btn = Q.el('button', 'answer-btn answer-' + (i % 4), a.text);
            btn.type = 'button';
            btn.setAttribute('data-answer-id', a.id);
            btn.addEventListener('click', function () { submitAnswer(a.id, btn); });
            answersEl.appendChild(btn);
        });
        show('question');
        startTimer(q.remainingSeconds || q.timeLimit);
    }

    async function submitAnswer(answerId, btn) {
        if (myAnswerId !== null) return;
        myAnswerId = answerId;
        answersEl.querySelectorAll('.answer-btn').forEach(function (b) { b.disabled = true; });
        btn.classList.add('answer-picked');
        try {
            await connection.invoke('SubmitAnswer', currentQuestion.id, answerId);
            document.getElementById('answer-status').textContent = 'Ответ принят! Ждём остальных…';
        } catch (err) {
            myAnswerId = null;
            answersEl.querySelectorAll('.answer-btn').forEach(function (b) { b.disabled = false; });
            btn.classList.remove('answer-picked');
            Q.toast(err.message || 'Не удалось отправить ответ', 'error');
        }
    }

    function revealCorrect(correctAnswerId) {
        answersEl.querySelectorAll('.answer-btn').forEach(function (b) {
            b.disabled = true;
            const id = parseInt(b.getAttribute('data-answer-id'), 10);
            if (id === correctAnswerId) b.classList.add('answer-correct-reveal');
            else if (id !== myAnswerId) b.classList.add('answer-wrong-reveal');
        });
    }

    // ── Подключение с автопереподключением ──
    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/game')
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(signalR.LogLevel.Information)
        .build();

    connection.onreconnecting(function () {
        banner.hidden = false;
        banner.textContent = 'Связь потеряна, переподключение…';
    });
    connection.onreconnected(function () {
        banner.hidden = true;
        // После переподключения заново вступаем в группу комнаты
        connection.invoke('JoinRoom', roomCode).catch(function (err) { Q.toast(err.message, 'error'); });
    });
    connection.onclose(function () {
        banner.hidden = false;
        banner.textContent = 'Соединение закрыто. Обновите страницу, чтобы вернуться в игру.';
    });

    // ── События сервера ──
    connection.on('RoomSnapshot', function (s) {
        Q.renderPlayers(lobbyPlayers, s.players);
        renderLeaderboard(s.leaderboard);
        if (s.status === 'Finished') {
            finishGame({ podium: (s.leaderboard || []).slice(0, 3), scores: s.leaderboard });
        } else if (s.status === 'Playing' && s.currentQuestion) {
            renderQuestion(s.currentQuestion);
        } else {
            show('lobby');
        }
    });

    connection.on('PlayerJoined', function (p) { Q.renderPlayers(lobbyPlayers, p.players); });
    connection.on('PlayerLeft', function (p) { Q.renderPlayers(lobbyPlayers, p.players); });

    connection.on('QuestionStarted', function (q) { renderQuestion(q); });

    connection.on('AnswerResult', function (r) {
        myResult = r;
        document.getElementById('answer-status').textContent = r.isCorrect
            ? 'Верно! +' + r.pointsEarned + ' очков'
            : 'Неверно. Очки не начислены.';
    });

    connection.on('AnswerSubmitted', function () { /* счётчик виден ведущему */ });

    connection.on('QuestionEnded', function (e) {
        stopTimer();
        timerNum.textContent = '0 с';
        timerFill.style.width = '0%';
        revealCorrect(e.correctAnswerId);
        renderLeaderboard(e.leaderboard);
        const title = document.getElementById('result-title');
        const points = document.getElementById('result-points');
        if (myResult && myResult.isCorrect) {
            title.textContent = 'Верный ответ!';
            points.textContent = '+' + myResult.pointsEarned;
            points.className = 'result-points result-good';
        } else {
            title.textContent = myAnswerId === null ? 'Вы не успели ответить' : 'Увы, неверно';
            points.textContent = '+0';
            points.className = 'result-points result-bad';
        }
        setTimeout(function () { show('result'); }, 1600);
    });

    connection.on('LeaderboardUpdated', function (scores) { renderLeaderboard(scores); });

    function finishGame(data) {
        stopTimer();
        Q.renderPodium(document.getElementById('podium'), data.podium);
        Q.renderScores(document.getElementById('final-scores'), data.scores, myNickname);
        renderLeaderboard(data.scores);
        show('finished');
    }
    connection.on('GameFinished', finishGame);

    connection.start()
        .then(function () { return connection.invoke('JoinRoom', roomCode); })
        .catch(function (err) {
            banner.hidden = false;
            banner.textContent = 'Не удалось подключиться: ' + (err.message || err);
        });
})();
