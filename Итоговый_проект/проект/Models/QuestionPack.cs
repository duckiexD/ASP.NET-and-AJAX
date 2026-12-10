namespace QuizLive.Models;

/// <summary>Пак вопросов — банк вопросов, создаваемый пользователем.</summary>
public class QuestionPack
{
    public int Id { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsPublic { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AppUser Author { get; set; } = null!;
    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<QuizPack> QuizPacks { get; set; } = new List<QuizPack>();
}
