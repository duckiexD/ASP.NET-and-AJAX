using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages.Play;

/// <summary>
/// Экран игрока /Play/{roomCode}. Вся динамика — через SignalR (GameHub).
/// </summary>
[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    public string RoomCode { get; set; } = string.Empty;
    public string QuizTitle { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Color { get; set; } = "default";

    public async Task<IActionResult> OnGetAsync(string roomCode)
    {
        var code = roomCode.Trim().ToUpperInvariant();
        var session = await _db.GameSessions.Include(s => s.Quiz)
            .FirstOrDefaultAsync(s => s.RoomCode == code);
        if (session is null) return NotFound();

        RoomCode = code;
        QuizTitle = session.Quiz.Title;
        var user = await _db.Users.FirstAsync(u => u.UserName == User.Identity!.Name);
        Nickname = user.UserName!;
        Color = user.NicknameColor;
        return Page();
    }
}
