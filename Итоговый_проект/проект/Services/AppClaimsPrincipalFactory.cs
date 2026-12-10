using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QuizLive.Models;

namespace QuizLive.Services;

/// <summary>
/// Добавляет в cookie-identity кастомные claims: цвет ника и полное имя,
/// чтобы layout рендерил их без запроса к БД на каждой странице.
/// </summary>
public class AppClaimsPrincipalFactory : UserClaimsPrincipalFactory<AppUser, IdentityRole>
{
    public AppClaimsPrincipalFactory(UserManager<AppUser> userManager,
        RoleManager<IdentityRole> roleManager, IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options) { }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("nickname_color", user.NicknameColor));
        identity.AddClaim(new Claim("full_name", user.FullName));
        return identity;
    }
}
