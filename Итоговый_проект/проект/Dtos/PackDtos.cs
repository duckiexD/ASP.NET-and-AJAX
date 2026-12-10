using System.ComponentModel.DataAnnotations;

namespace QuizLive.Dtos;

/// <summary>Элемент списка паков (краткий контракт).</summary>
public record PackListItemDto(int Id, string Title, string Category, bool IsPublic,
    string AuthorId, string AuthorName, int QuestionCount, DateTime CreatedAt);

/// <summary>Пак целиком, с вопросами и ответами.</summary>
public record PackDetailDto(int Id, string Title, string Category, bool IsPublic,
    string AuthorId, string AuthorName, DateTime CreatedAt, List<QuestionDto> Questions);

public record QuestionDto(int Id, string Text, int Points, int OrderIndex, List<AnswerDto> Answers);

public record AnswerDto(int Id, string Text, bool IsCorrect);

/// <summary>Создание пака. UserId берётся из claims JWT, а не из тела.</summary>
public class CreatePackDto
{
    [Required(ErrorMessage = "Название обязательно")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
    public string Title { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Категория: до 50 символов")]
    public string Category { get; set; } = string.Empty;

    /// <summary>Публикация доступна только ролям Author/Admin.</summary>
    public bool IsPublic { get; set; }
}

public class UpdatePackDto
{
    [Required(ErrorMessage = "Название обязательно")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
    public string Title { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Категория: до 50 символов")]
    public string Category { get; set; } = string.Empty;

    public bool IsPublic { get; set; }
}
