using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;

namespace QuizLive.Pages.Host;

/// <summary>
/// Панель ведущего /Host/{roomCode}. Управление игрой — через SignalR.
/// Доступ: ведущий этой сессии или Admin.
/// </summary>
[Authorize]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    public string RoomCode { get; set; } = string.Empty;
    public string QuizTitle { get; set; } = string.Empty;
    public int TotalQuestions { get; set; }

    public async Task<IActionResult> OnGetAsync(string roomCode)
    {
        var code = roomCode.Trim().ToUpperInvariant();
        var session = await _db.GameSessions
            .Include(s => s.Quiz).ThenInclude(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .FirstOrDefaultAsync(s => s.RoomCode == code);
        if (session is null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (session.HostId != userId && !User.IsInRole("Admin")) return Forbid();

        RoomCode = code;
        QuizTitle = session.Quiz.Title;
        TotalQuestions = session.Quiz.QuizPacks.Sum(qp => qp.Pack.Questions.Count);
        return Page();
    }
}
