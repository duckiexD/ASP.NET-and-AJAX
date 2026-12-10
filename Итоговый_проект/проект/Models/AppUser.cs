using Microsoft.AspNetCore.Identity;

namespace QuizLive.Models;

/// <summary>Пользователь приложения (расширенный IdentityUser).</summary>
public class AppUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    /// <summary>Ключ цвета ника из палитры (red, blue, ...). Меняется только ролью Author+.</summary>
    public string NicknameColor { get; set; } = "default";

    public ICollection<QuestionPack> Packs { get; set; } = new List<QuestionPack>();
    public ICollection<Quiz> Quizzes { get; set; } = new List<Quiz>();
    public ICollection<GameSession> GameSessions { get; set; } = new List<GameSession>();
    public ICollection<PlayerResponse> PlayerResponses { get; set; } = new List<PlayerResponse>();
}
