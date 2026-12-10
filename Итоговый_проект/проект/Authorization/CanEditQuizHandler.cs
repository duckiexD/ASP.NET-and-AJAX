using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using QuizLive.Models;

namespace QuizLive.Authorization;

/// <summary>
/// Resource-based авторизация квиза: срабатывает, если
/// User.IsInRole("Admin") ИЛИ quiz.HostId == UserId.
/// </summary>
public class CanEditQuizHandler : AuthorizationHandler<CanEditQuizRequirement, Quiz>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        CanEditQuizRequirement requirement, Quiz resource)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (context.User.IsInRole("Admin") || (userId is not null && resource.HostId == userId))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}
