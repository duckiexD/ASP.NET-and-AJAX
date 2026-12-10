using System.ComponentModel.DataAnnotations;

namespace QuizLive.Dtos;

// DTO для AJAX-обработчиков Razor Pages (JSON-тело запроса)

public record IdDto(int Id);
public record PackIdDto(int PackId);
public record MovePackDto(int PackId, string Direction);
public record SetRoleDto(string UserId, string Role);
public record ColorDto(string Color);

/// <summary>Новый вопрос: текст, очки и ровно 4 варианта ответа (один правильный).</summary>
public class AddQuestionDto
{
    [Required(ErrorMessage = "Текст вопроса обязателен")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Вопрос: от 5 до 500 символов")]
    public string Text { get; set; } = string.Empty;

    [Range(50, 1000, ErrorMessage = "Очки: от 50 до 1000")]
    public int Points { get; set; } = 100;

    [Required]
    [MinLength(4, ErrorMessage = "Нужно 4 варианта ответа")]
    [MaxLength(4, ErrorMessage = "Нужно ровно 4 варианта ответа")]
    public List<AnswerInputDto> Answers { get; set; } = new();
}

public class AnswerInputDto
{
    [Required(ErrorMessage = "Текст ответа обязателен")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "Ответ: до 255 символов")]
    public string Text { get; set; } = string.Empty;

    public bool IsCorrect { get; set; }
}
