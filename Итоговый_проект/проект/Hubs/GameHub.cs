using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Models;
using QuizLive.Services;

namespace QuizLive.Hubs;

/// <summary>
/// Игровой хаб. Защищён [Authorize]: неавторизованный клиент подключиться не может.
/// Группа room_{RoomCode} — все участники конкретной игры (ведущий + игроки).
/// </summary>
[Authorize]
public class GameHub : Hub
{
    private readonly AppDbContext _db;
    private readonly GameStateManager _state;
    private readonly QuestionTimerService _timer;
    private readonly ILogger<GameHub> _logger;

    public GameHub(AppDbContext db, GameStateManager state, QuestionTimerService timer, ILogger<GameHub> logger)
    {
        _db = db;
        _state = state;
        _timer = timer;
        _logger = logger;
    }

    private string UserId => Context.UserIdentifier
        ?? throw new HubException("Не удалось определить пользователя");

    private static string GroupName(string roomCode) => $"room_{roomCode}";

    // ── Жизненный цикл подключения ─────────────────────────────────
    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("SignalR: подключился {User} ({Connection})",
            Context.User?.Identity?.Name, Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Осмысленная обработка отключения: убираем игрока и уведомляем остальных
        if (_state.TryGetRoomByConnection(Context.ConnectionId, out var room) && room is not null)
        {
            _state.UnmapConnection(Context.ConnectionId);
            if (room.Players.TryGetValue(UserId, out var player))
            {
                lock (player.ConnectionIds) player.ConnectionIds.Remove(Context.ConnectionId);
                if (player.ConnectionIds.Count == 0)
                {
                    room.Players.TryRemove(UserId, out _);
                    await Clients.Group(GroupName(room.RoomCode))
                        .SendAsync("PlayerLeft", new { userId = UserId, players = PlayerList(room) });
                }
            }
        }
        _logger.LogInformation(exception, "SignalR: отключился {User} ({Connection})",
            Context.User?.Identity?.Name, Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    // ── Клиент → Сервер ────────────────────────────────────────────

    /// <summary>Вход в комнату (игрок или ведущий). Повторный вызов — после переподключения.</summary>
    public async Task JoinRoom(string roomCode)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
            throw new HubException("Укажите код комнаты");
        roomCode = roomCode.Trim().ToUpperInvariant();

        var session = await _db.GameSessions
            .Include(s => s.Quiz).ThenInclude(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .FirstOrDefaultAsync(s => s.RoomCode == roomCode);
        if (session is null)
            throw new HubException($"Комната {roomCode} не найдена");
        if (session.Status == GameStatus.Finished && !_state.TryGetRoom(roomCode, out _))
            throw new HubException("Эта игра уже завершена");

        var questionIds = session.Quiz.QuizPacks
            .OrderBy(qp => qp.OrderIndex)
            .SelectMany(qp => qp.Pack.Questions.OrderBy(q => q.OrderIndex).Select(q => q.Id))
            .ToList();
        if (questionIds.Count == 0)
            throw new HubException("В квизе нет вопросов — ведущий должен добавить паки");

        var room = _state.GetOrCreateRoom(session, session.Quiz.Title, questionIds);
        _state.MapConnection(Context.ConnectionId, roomCode);
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(roomCode));

        var user = await _db.Users.FirstAsync(u => u.Id == UserId);
        var player = room.Players.GetOrAdd(UserId, _ => new RoomPlayer
        {
            UserId = UserId,
            Nickname = user.UserName ?? "Игрок",
            Color = user.NicknameColor,
            IsHost = UserId == session.HostId
        });
        lock (player.ConnectionIds) player.ConnectionIds.Add(Context.ConnectionId);

        await Clients.Group(GroupName(roomCode)).SendAsync("PlayerJoined",
            new { userId = UserId, nickname = player.Nickname, players = PlayerList(room) });

        // Персональный снапшот состояния (в т.ч. для клиента после переподключения)
        object? currentQuestion = null;
        if (room.Status == GameStatus.Playing && room.QuestionActive)
        {
            currentQuestion = await BuildQuestionDto(room.CurrentQuestionId, room);
        }
        var leaderboard = room.Status != GameStatus.Waiting
            ? await ScoreCalculator.BuildLeaderboardAsync(_db, room)
            : new List<ScoreEntry>();

        await Clients.Caller.SendAsync("RoomSnapshot", new
        {
            roomCode = room.RoomCode,
            quizTitle = room.QuizTitle,
            status = room.Status.ToString(),
            isHost = player.IsHost,
            players = PlayerList(room),
            questionIndex = room.CurrentQuestionIndex,
            totalQuestions = room.QuestionIds.Count,
            timeLimit = room.TimeLimitSeconds,
            remainingSeconds = room.RemainingSeconds,
            currentQuestion,
            leaderboard
        });

        _logger.LogInformation("Комната {Room}: вошёл {Nick}", roomCode, player.Nickname);
    }

    /// <summary>Ответ игрока. Сервер считает очки и сохраняет PlayerResponse в БД.</summary>
    public async Task SubmitAnswer(int questionId, int answerId)
    {
        if (!_state.TryGetRoomByConnection(Context.ConnectionId, out var room) || room is null)
            throw new HubException("Вы не в комнате");
        if (room.Status != GameStatus.Playing || !room.QuestionActive)
            throw new HubException("Вопрос уже не принимается");
        if (questionId != room.CurrentQuestionId)
            throw new HubException("Этот вопрос уже неактивен");
        if (!room.AnsweredCurrentQuestion.TryAdd(UserId, 0))
            throw new HubException("Вы уже ответили на этот вопрос");

        var answer = await _db.Answers.Include(a => a.Question)
            .FirstOrDefaultAsync(a => a.Id == answerId && a.QuestionId == questionId);
        if (answer is null)
        {
            room.AnsweredCurrentQuestion.TryRemove(UserId, out _);
            throw new HubException("Вариант ответа не найден");
        }

        var elapsed = (DateTime.UtcNow - room.QuestionStartedAtUtc).TotalSeconds;
        var points = ScoreCalculator.CalculatePoints(answer.Question.Points, answer.IsCorrect, elapsed, room.TimeLimitSeconds);

        _db.PlayerResponses.Add(new PlayerResponse
        {
            GameSessionId = room.GameSessionId,
            UserId = UserId,
            QuestionId = questionId,
            AnswerId = answerId,
            PointsEarned = points,
            AnsweredAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        // Личный результат игроку
        await Clients.Caller.SendAsync("AnswerResult", new { questionId, answerId, isCorrect = answer.IsCorrect, pointsEarned = points });
        // Счётчик ответивших — ведущему и всем в группе
        await Clients.Group(GroupName(room.RoomCode)).SendAsync("AnswerSubmitted", new
        {
            answeredCount = room.AnsweredCurrentQuestion.Count,
            totalPlayers = room.Players.Values.Count(p => !p.IsHost)
        });
        // Обновление лидерборда (GroupBy + Sum по PlayerResponse)
        var leaderboard = await ScoreCalculator.BuildLeaderboardAsync(_db, room);
        await Clients.Group(GroupName(room.RoomCode)).SendAsync("LeaderboardUpdated", leaderboard);
    }

    /// <summary>Запуск игры — только ведущий этой комнаты или Admin.</summary>
    public async Task StartGame()
    {
        var room = GetHostRoom();
        if (room.Status != GameStatus.Waiting)
            throw new HubException("Игра уже запущена");
        if (room.Players.Values.Count(p => !p.IsHost) == 0)
            throw new HubException("В лобби нет игроков — дождитесь подключений");

        room.Status = GameStatus.Playing;
        await UpdateSessionStatus(room.GameSessionId, GameStatus.Playing);
        await StartQuestion(room, 0);
    }

    /// <summary>Следующий вопрос (или финал, если вопросы кончились) — только ведущий.</summary>
    public async Task NextQuestion()
    {
        var room = GetHostRoom();
        if (room.Status != GameStatus.Playing)
            throw new HubException("Игра не идёт");
        if (room.QuestionActive)
            throw new HubException("Дождитесь окончания таймера вопроса");

        if (room.CurrentQuestionIndex + 1 < room.QuestionIds.Count)
            await StartQuestion(room, room.CurrentQuestionIndex + 1);
        else
            await FinishGame(room);
    }

    /// <summary>Досрочное завершение игры — только ведущий.</summary>
    public async Task EndGame()
    {
        var room = GetHostRoom();
        await FinishGame(room);
    }

    // ── Внутренняя логика ──────────────────────────────────────────

    private RoomState GetHostRoom()
    {
        if (!_state.TryGetRoomByConnection(Context.ConnectionId, out var room) || room is null)
            throw new HubException("Вы не в комнате");
        if (room.HostId != UserId && !Context.User!.IsInRole("Admin"))
            throw new HubException("Управлять игрой может только ведущий");
        return room;
    }

    private async Task StartQuestion(RoomState room, int index)
    {
        _timer.CancelRoomTimer(room.RoomCode);
        room.CurrentQuestionIndex = index;
        room.QuestionActive = true;
        room.QuestionStartedAtUtc = DateTime.UtcNow;
        room.AnsweredCurrentQuestion.Clear();

        var dto = await BuildQuestionDto(room.QuestionIds[index], room);
        await Clients.Group(GroupName(room.RoomCode)).SendAsync("QuestionStarted", dto);

        // Таймер конца вопроса обслуживает фоновый сервис (IHubContext)
        _timer.ScheduleQuestionEnd(room.RoomCode, index, room.TimeLimitSeconds);
    }

    private async Task FinishGame(RoomState room)
    {
        _timer.CancelRoomTimer(room.RoomCode);
        room.QuestionActive = false;
        room.Status = GameStatus.Finished;
        await UpdateSessionStatus(room.GameSessionId, GameStatus.Finished);

        var leaderboard = await ScoreCalculator.BuildLeaderboardAsync(_db, room);
        await Clients.Group(GroupName(room.RoomCode)).SendAsync("GameFinished", new
        {
            podium = leaderboard.Take(3),
            scores = leaderboard
        });
        _logger.LogInformation("Комната {Room}: игра завершена", room.RoomCode);
    }

    private async Task UpdateSessionStatus(int sessionId, GameStatus status)
    {
        var session = await _db.GameSessions.FindAsync(sessionId);
        if (session is not null)
        {
            session.Status = status;
            await _db.SaveChangesAsync();
        }
    }

    /// <summary>DTO вопроса для игроков — БЕЗ признака правильного ответа.</summary>
    private async Task<object> BuildQuestionDto(int questionId, RoomState room)
    {
        var q = await _db.Questions.Include(q => q.Answers).FirstAsync(q => q.Id == questionId);
        return new
        {
            id = q.Id,
            text = q.Text,
            points = q.Points,
            index = room.CurrentQuestionIndex,
            total = room.QuestionIds.Count,
            timeLimit = room.TimeLimitSeconds,
            remainingSeconds = room.RemainingSeconds,
            answers = q.Answers.Select(a => new { id = a.Id, text = a.Text })
        };
    }

    private static object PlayerList(RoomState room) =>
        room.Players.Values
            .OrderByDescending(p => p.IsHost)
            .ThenBy(p => p.Nickname)
            .Select(p => new { userId = p.UserId, nickname = p.Nickname, color = p.Color, isHost = p.IsHost });
}
