using System.Collections.Concurrent;
using QuizLive.Models;

namespace QuizLive.Services;

/// <summary>Игрок в комнате (отслеживается в памяти хаба).</summary>
public class RoomPlayer
{
    public string UserId { get; init; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Color { get; set; } = "default";
    public bool IsHost { get; set; }
    public HashSet<string> ConnectionIds { get; } = new();
}

/// <summary>Состояние игровой комнаты в памяти сервера.</summary>
public class RoomState
{
    public string RoomCode { get; init; } = string.Empty;
    public int GameSessionId { get; init; }
    public string QuizTitle { get; init; } = string.Empty;
    public string HostId { get; init; } = string.Empty;
    public List<int> QuestionIds { get; init; } = new();
    public int TimeLimitSeconds { get; init; } = 20;

    public GameStatus Status { get; set; } = GameStatus.Waiting;
    public int CurrentQuestionIndex { get; set; } = -1;
    public bool QuestionActive { get; set; }
    public DateTime QuestionStartedAtUtc { get; set; }

    public ConcurrentDictionary<string, RoomPlayer> Players { get; } = new();
    public ConcurrentDictionary<string, byte> AnsweredCurrentQuestion { get; } = new();

    public int CurrentQuestionId => CurrentQuestionIndex >= 0 && CurrentQuestionIndex < QuestionIds.Count
        ? QuestionIds[CurrentQuestionIndex]
        : -1;

    public double RemainingSeconds => QuestionActive
        ? Math.Max(0, TimeLimitSeconds - (DateTime.UtcNow - QuestionStartedAtUtc).TotalSeconds)
        : 0;
}

/// <summary>
/// Singleton-хранилище состояний комнат + отображение connection → room.
/// Используется и хабом, и фоновым QuestionTimerService.
/// </summary>
public class GameStateManager
{
    private readonly ConcurrentDictionary<string, RoomState> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _connectionRooms = new();

    public RoomState GetOrCreateRoom(GameSession session, string quizTitle, List<int> questionIds, int timeLimit = 20)
    {
        return _rooms.GetOrAdd(session.RoomCode, _ => new RoomState
        {
            RoomCode = session.RoomCode,
            GameSessionId = session.Id,
            QuizTitle = quizTitle,
            HostId = session.HostId,
            QuestionIds = questionIds,
            TimeLimitSeconds = timeLimit,
            Status = session.Status
        });
    }

    public bool TryGetRoom(string roomCode, out RoomState? room) => _rooms.TryGetValue(roomCode, out room);

    public void MapConnection(string connectionId, string roomCode) => _connectionRooms[connectionId] = roomCode;

    public bool TryGetRoomByConnection(string connectionId, out RoomState? room)
    {
        room = null;
        return _connectionRooms.TryGetValue(connectionId, out var code) && _rooms.TryGetValue(code, out room);
    }

    public void UnmapConnection(string connectionId) => _connectionRooms.TryRemove(connectionId, out _);
}
