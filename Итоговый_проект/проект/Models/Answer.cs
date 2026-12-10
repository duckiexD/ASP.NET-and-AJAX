namespace QuizLive.Models;

/// <summary>Вариант ответа на вопрос.</summary>
public class Answer
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }

    public Question Question { get; set; } = null!;
    public ICollection<PlayerResponse> PlayerResponses { get; set; } = new List<PlayerResponse>();
}
