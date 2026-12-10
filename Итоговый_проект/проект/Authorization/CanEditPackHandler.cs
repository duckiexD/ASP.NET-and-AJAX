using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using QuizLive.Models;

namespace QuizLive.Authorization;

/// <summary>
/// Resource-based авторизация пака: срабатывает, если
/// User.IsInRole("Admin") ИЛИ pack.AuthorId == UserId.
/// </summary>
public class CanEditPackHandler : AuthorizationHandler<CanEditPackRequirement, QuestionPack>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        CanEditPackRequirement requirement, QuestionPack resource)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (context.User.IsInRole("Admin") || (userId is not null && resource.AuthorId == userId))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}
