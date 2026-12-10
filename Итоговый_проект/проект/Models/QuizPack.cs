namespace QuizLive.Models;

/// <summary>Связующая сущность M:N между Quiz и QuestionPack (составной ключ).</summary>
public class QuizPack
{
    public int QuizId { get; set; }
    public int PackId { get; set; }
    public int OrderIndex { get; set; }

    public Quiz Quiz { get; set; } = null!;
    public QuestionPack Pack { get; set; } = null!;
}
