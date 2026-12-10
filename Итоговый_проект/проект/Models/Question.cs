namespace QuizLive.Models;

/// <summary>Вопрос внутри пака.</summary>
public class Question
{
    public int Id { get; set; }
    public int PackId { get; set; }
    public string Text { get; set; } = string.Empty;

    /// <summary>Базовые очки за правильный ответ.</summary>
    public int Points { get; set; } = 100;
    public int OrderIndex { get; set; }

    public QuestionPack Pack { get; set; } = null!;
    public ICollection<Answer> Answers { get; set; } = new List<Answer>();
    public ICollection<PlayerResponse> PlayerResponses { get; set; } = new List<PlayerResponse>();
}
