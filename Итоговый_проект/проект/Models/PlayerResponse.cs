namespace QuizLive.Models;

/// <summary>Ответ игрока в конкретной игре (источник данных для лидерборда).</summary>
public class PlayerResponse
{
    public int Id { get; set; }
    public int GameSessionId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int QuestionId { get; set; }
    public int AnswerId { get; set; }
    public int PointsEarned { get; set; }
    public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;

    public GameSession GameSession { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public Question Question { get; set; } = null!;
    public Answer Answer { get; set; } = null!;
}
