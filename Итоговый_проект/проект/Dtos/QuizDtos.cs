using System.ComponentModel.DataAnnotations;

namespace QuizLive.Dtos;

/// <summary>Контракт квиза v1.</summary>
public record QuizDtoV1(int Id, string Title, string Category, string HostId,
    DateTime CreatedAt, List<QuizPackItemDto> Packs);

/// <summary>
/// Контракт квиза v2 — ОСМЫСЛЕННОЕ ОТЛИЧИЕ: добавлено поле TotalQuestions
/// (суммарное число вопросов во всех паках квиза).
/// </summary>
public record QuizDtoV2(int Id, string Title, string Category, string HostId,
    DateTime CreatedAt, int TotalQuestions, List<QuizPackItemDto> Packs);

public record QuizPackItemDto(int PackId, string PackTitle, int OrderIndex, int QuestionCount);

public class CreateQuizDto
{
    [Required(ErrorMessage = "Название обязательно")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
    public string Title { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Категория: до 50 символов")]
    public string Category { get; set; } = string.Empty;

    /// <summary>Паки для сборки квиза (свои или публичные).</summary>
    public List<int> PackIds { get; set; } = new();
}

public class UpdateQuizDto
{
    [Required(ErrorMessage = "Название обязательно")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
    public string Title { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Категория: до 50 символов")]
    public string Category { get; set; } = string.Empty;

    /// <summary>Если передан — полностью заменяет состав паков квиза.</summary>
    public List<int>? PackIds { get; set; }
}
