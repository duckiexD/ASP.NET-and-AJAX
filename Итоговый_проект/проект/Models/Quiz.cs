namespace QuizLive.Models;

/// <summary>Квиз — собирается ведущим из паков вопросов.</summary>
public class Quiz
{
    public int Id { get; set; }
    public string HostId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AppUser Host { get; set; } = null!;
    public ICollection<QuizPack> QuizPacks { get; set; } = new List<QuizPack>();
    public ICollection<GameSession> GameSessions { get; set; } = new List<GameSession>();
}
