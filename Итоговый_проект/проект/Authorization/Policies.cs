using Microsoft.AspNetCore.Authorization;

namespace QuizLive.Authorization;

/// <summary>Имена политик авторизации (используются в [Authorize] и IAuthorizationService).</summary>
public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string CanHostGame = "CanHostGame";
    public const string CanEditPack = "CanEditPack";
    public const string CanEditQuiz = "CanEditQuiz";
    public const string CanCustomizeProfile = "CanCustomizeProfile";
}

/// <summary>Требование: редактировать пак может только его автор или Admin.</summary>
public class CanEditPackRequirement : IAuthorizationRequirement { }

/// <summary>Требование: редактировать квиз может только его ведущий-владелец или Admin.</summary>
public class CanEditQuizRequirement : IAuthorizationRequirement { }
