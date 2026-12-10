using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Hubs;

namespace QuizLive.Services;

/// <summary>
/// Фоновый сервис таймера вопросов. Работает ВНЕ хаба и отправляет событие
/// QuestionEnded через IHubContext&lt;GameHub&gt; — требование блока SignalR.
/// </summary>
public class QuestionTimerService : BackgroundService
{
    private record TimerItem(string RoomCode, int QuestionIndex, int DelaySeconds, CancellationToken Token);

    private readonly Channel<TimerItem> _channel = Channel.CreateUnbounded<TimerItem>();
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _roomCts = new();
    private readonly GameStateManager _state;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<QuestionTimerService> _logger;

    public QuestionTimerService(GameStateManager state, IHubContext<GameHub> hubContext,
        IServiceScopeFactory scopeFactory, ILogger<QuestionTimerService> logger)
    {
        _state = state;
        _hubContext = hubContext;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>Запланировать конец вопроса для комнаты (предыдущий таймер отменяется).</summary>
    public void ScheduleQuestionEnd(string roomCode, int questionIndex, int seconds)
    {
        CancelRoomTimer(roomCode);
        var cts = new CancellationTokenSource();
        _roomCts[roomCode] = cts;
        _channel.Writer.TryWrite(new TimerItem(roomCode, questionIndex, seconds, cts.Token));
    }

    /// <summary>Отменить таймер комнаты (ведущий нажал «Дальше» или завершил игру).</summary>
    public void CancelRoomTimer(string roomCode)
    {
        if (_roomCts.TryRemove(roomCode, out var old))
        {
            old.Cancel();
            old.Dispose();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(item.DelaySeconds), item.Token);
            }
            catch (OperationCanceledException)
            {
                continue; // таймер отменён ведущим — вопрос уже закрыт
            }

            try
            {
                await OnQuestionExpired(item.RoomCode, item.QuestionIndex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка таймера вопроса в комнате {Room}", item.RoomCode);
            }
        }
    }

    private async Task OnQuestionExpired(string roomCode, int questionIndex)
    {
        if (!_state.TryGetRoom(roomCode, out var room) || room is null) return;
        if (!room.QuestionActive || room.CurrentQuestionIndex != questionIndex) return; // устаревший таймер

        room.QuestionActive = false;
        _roomCts.TryRemove(roomCode, out _);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var correctAnswerId = await db.Answers
            .Where(a => a.QuestionId == room.CurrentQuestionId && a.IsCorrect)
            .Select(a => a.Id)
            .FirstOrDefaultAsync();

        var leaderboard = await ScoreCalculator.BuildLeaderboardAsync(db, room);

        // Событие отправляется НЕ из хаба, а из фонового сервиса через IHubContext
        await _hubContext.Clients.Group($"room_{roomCode}")
            .SendAsync("QuestionEnded", new { questionId = room.CurrentQuestionId, correctAnswerId, leaderboard });

        _logger.LogInformation("Таймер: вопрос {Index} в комнате {Room} завершён", questionIndex, roomCode);
    }
}
