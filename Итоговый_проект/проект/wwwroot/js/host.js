// Панель ведущего: SignalR-клиент GameHub, управление ходом игры.
(function () {
    'use strict';
    const Q = window.QuizLive;
    const root = document.getElementById('game-root');
    const roomCode = root.getAttribute('data-room');
    const totalQuestions = parseInt(root.getAttribute('data-total'), 10);

    const banner = document.getElementById('connection-banner');
    const screens = {
        lobby: document.getElementById('screen-lobby'),
        question: document.getElementById('screen-question'),
        finished: document.getElementById('screen-finished')
    };
    const lobbyPlayers = document.getElementById('lobby-players');
    const playerCount = document.getElementById('player-count');
    const leaderboardEl = document.getElementById('leaderboard');
    const leaderboardEmpty = document.getElementById('leaderboard-empty');
    const answersEl = document.getElementById('answers');
    const timerFill = document.getElementById('timer-fill');
    const timerNum = document.getElementById('q-timer');
    const hostControls = document.getElementById('host-controls');
    const btnNext = document.getElementById('btn-next');

    let currentIndex = -1;
    let timerInterval = null;
    let timerEndsAt = 0;

    function show(name) {
        Object.keys(screens).forEach(function (k) { screens[k].hidden = k !== name; });
    }

    function renderLeaderboard(scores) {
        Q.renderScores(leaderboardEl, scores, null);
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
        connection.invoke('JoinRoom', roomCode).catch(function (err) { Q.toast(err.message, 'error'); });
    });
    connection.onclose(function () {
        banner.hidden = false;
        banner.textContent = 'Соединение закрыто. Обновите страницу.';
    });

    connection.on('RoomSnapshot', function (s) {
        updatePlayers(s.players);
        renderLeaderboard(s.leaderboard);
        if (s.status === 'Finished') {
            finishGame({ podium: (s.leaderboard || []).slice(0, 3), scores: s.leaderboard });
        } else if (s.status === 'Playing' && s.currentQuestion) {
            renderQuestion(s.currentQuestion);
            hostControls.hidden = false; // вопрос уже шёл — показываем управление
        } else {
            show('lobby');
        }
    });

    function updatePlayers(players) {
        Q.renderPlayers(lobbyPlayers, players);
        playerCount.textContent = (players || []).filter(function (p) { return !p.isHost; }).length;
    }
    connection.on('PlayerJoined', function (p) { updatePlayers(p.players); });
    connection.on('PlayerLeft', function (p) { updatePlayers(p.players); });

    function renderQuestion(q) {
        currentIndex = q.index;
        document.getElementById('q-progress').textContent = 'Вопрос ' + (q.index + 1) + ' / ' + q.total;
        document.getElementById('q-text').textContent = q.text;
        document.getElementById('answered-counter').textContent = 'Ответов: 0';
        hostControls.hidden = true;
        answersEl.textContent = '';
        q.answers.forEach(function (a, i) {
            const btn = Q.el('button', 'answer-btn answer-' + (i % 4), a.text);
            btn.type = 'button';
            btn.disabled = true;
            btn.setAttribute('data-answer-id', a.id);
            answersEl.appendChild(btn);
        });
        show('question');
        startTimer(q.remainingSeconds || q.timeLimit);
    }
    connection.on('QuestionStarted', renderQuestion);

    connection.on('AnswerSubmitted', function (a) {
        document.getElementById('answered-counter').textContent = 'Ответов: ' + a.answeredCount + ' / ' + a.totalPlayers;
    });

    connection.on('QuestionEnded', function (e) {
        stopTimer();
        timerNum.textContent = '0 с';
        timerFill.style.width = '0%';
        answersEl.querySelectorAll('.answer-btn').forEach(function (b) {
            const id = parseInt(b.getAttribute('data-answer-id'), 10);
            b.classList.add(id === e.correctAnswerId ? 'answer-correct-reveal' : 'answer-wrong-reveal');
        });
        renderLeaderboard(e.leaderboard);
        hostControls.hidden = false;
        btnNext.textContent = (currentIndex + 1 >= totalQuestions) ? 'Показать итоги' : 'Следующий вопрос';
    });

    connection.on('LeaderboardUpdated', renderLeaderboard);

    function finishGame(data) {
        stopTimer();
        Q.renderPodium(document.getElementById('podium'), data.podium);
        Q.renderScores(document.getElementById('final-scores'), data.scores, null);
        renderLeaderboard(data.scores);
        show('finished');
    }
    connection.on('GameFinished', finishGame);

    // ── Управление игрой ──
    document.getElementById('btn-start').addEventListener('click', function () {
        connection.invoke('StartGame').catch(function (err) { Q.toast(err.message, 'error'); });
    });
    btnNext.addEventListener('click', function () {
        connection.invoke('NextQuestion').catch(function (err) { Q.toast(err.message, 'error'); });
    });
    document.getElementById('btn-end').addEventListener('click', function () {
        if (window.confirm('Завершить игру досрочно?')) {
            connection.invoke('EndGame').catch(function (err) { Q.toast(err.message, 'error'); });
        }
    });

    connection.start()
        .then(function () { return connection.invoke('JoinRoom', roomCode); })
        .catch(function (err) {
            banner.hidden = false;
            banner.textContent = 'Не удалось подключиться: ' + (err.message || err);
        });
})();
