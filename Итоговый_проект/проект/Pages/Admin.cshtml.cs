using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Dtos;
using QuizLive.Models;

namespace QuizLive.Pages;

/// <summary>Админ-панель: только роль Admin ([Authorize(Roles = "Admin")]).</summary>
[Authorize(Roles = "Admin")]
public class AdminModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _userManager;

    public AdminModel(AppDbContext db, UserManager<AppUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public List<UserRow> Users { get; set; } = new();
    public List<QuestionPack> AllPacks { get; set; } = new();
    public List<GameSession> Sessions { get; set; } = new();

    public record UserRow(AppUser User, IList<string> Roles);

    public async Task OnGetAsync()
    {
        var users = await _db.Users.OrderBy(u => u.UserName).ToListAsync();
        foreach (var user in users)
            Users.Add(new UserRow(user, await _userManager.GetRolesAsync(user)));

        AllPacks = await _db.QuestionPacks.Include(p => p.Author).Include(p => p.Questions)
            .OrderByDescending(p => p.CreatedAt).ToListAsync();
        Sessions = await _db.GameSessions.Include(s => s.Quiz)
            .OrderByDescending(s => s.CreatedAt).Take(10).ToListAsync();
    }

    /// <summary>AJAX: смена роли пользователя (модерация ролей).</summary>
    public async Task<IActionResult> OnPostSetRoleAsync([FromBody] SetRoleDto dto)
    {
        if (!DbInitializer.Roles.Contains(dto.Role))
            return BadRequest(new { message = "Неизвестная роль" });

        var user = await _userManager.FindByIdAsync(dto.UserId);
        if (user is null) return NotFound(new { message = "Пользователь не найден" });

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Id == currentUserId && dto.Role != "Admin")
            return BadRequest(new { message = "Нельзя снять роль Admin с самого себя" });

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, dto.Role);

        return new JsonResult(new { ok = true, userId = user.Id, role = dto.Role });
    }

    /// <summary>AJAX: модерация контента — удаление любого пака (каскадно).</summary>
    public async Task<IActionResult> OnPostDeletePackAsync([FromBody] IdDto dto)
    {
        var pack = await _db.QuestionPacks.FirstOrDefaultAsync(p => p.Id == dto.Id);
        if (pack is null) return NotFound(new { message = "Пак не найден" });

        _db.QuestionPacks.Remove(pack);
        await _db.SaveChangesAsync();
        return new JsonResult(new { ok = true });
    }
}
