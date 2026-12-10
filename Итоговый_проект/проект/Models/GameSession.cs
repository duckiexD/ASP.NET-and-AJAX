namespace QuizLive.Models;

public enum GameStatus
{
    Waiting = 0,   // лобби, игроки подключаются
    Playing = 1,   // игра идёт
    Finished = 2   // игра завершена, показан пьедестал
}

/// <summary>Запущенная игровая сессия с уникальным кодом комнаты.</summary>
public class GameSession
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public string HostId { get; set; } = string.Empty;
    public string RoomCode { get; set; } = string.Empty;
    public GameStatus Status { get; set; } = GameStatus.Waiting;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Quiz Quiz { get; set; } = null!;
    public AppUser Host { get; set; } = null!;
    public ICollection<PlayerResponse> PlayerResponses { get; set; } = new List<PlayerResponse>();
}
