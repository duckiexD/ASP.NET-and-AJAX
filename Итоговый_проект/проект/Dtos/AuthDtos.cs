using System.ComponentModel.DataAnnotations;

namespace QuizLive.Dtos;

/// <summary>Тело запроса на логин в API.</summary>
public class LoginDto
{
    [Required(ErrorMessage = "E-mail обязателен")]
    [EmailAddress(ErrorMessage = "Некорректный e-mail")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обязателен")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Ответ с JWT-токеном.</summary>
public record LoginResultDto(string Token, DateTime ExpiresAtUtc, string UserId, string Email, IList<string> Roles);
