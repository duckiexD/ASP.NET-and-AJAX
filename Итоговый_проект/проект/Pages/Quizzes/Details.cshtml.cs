using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages.Quizzes;

/// <summary>Детальная страница квиза: состав паков, запуск игры (Host/Admin).</summary>
public class DetailsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public DetailsModel(AppDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public Quiz Quiz { get; set; } = null!;
    public bool CanEdit { get; set; }
    public bool CanStart { get; set; }
    public List<GameSession> RecentSessions { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var quiz = await _db.Quizzes
            .Include(q => q.Host)
            .Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Author)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return NotFound();

        Quiz = quiz;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        CanEdit = (await _auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz)).Succeeded;
        CanStart = (User.IsInRole("Host") || User.IsInRole("Admin")) && (quiz.HostId == userId || User.IsInRole("Admin"));

        RecentSessions = await _db.GameSessions
            .Where(s => s.QuizId == id)
            .OrderByDescending(s => s.CreatedAt)
            .Take(5)
            .ToListAsync();
        return Page();
    }

    /// <summary>Запуск игры: создаём GameSession с уникальным RoomCode → панель ведущего.</summary>
    public async Task<IActionResult> OnPostStartAsync(int id)
    {
        // Ролевая проверка CanHostGame (атрибут [Authorize] нельзя вешать на handler-метод)
        if (!User.IsInRole("Host") && !User.IsInRole("Admin")) return Forbid();

        var quiz = await _db.Quizzes.Include(q => q.QuizPacks).FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (quiz.HostId != userId && !User.IsInRole("Admin")) return Forbid();
        if (quiz.QuizPacks.Count == 0)
        {
            TempData["Error"] = "Сначала добавьте в квиз хотя бы один пак с вопросами";
            return RedirectToPage(new { id });
        }

        var session = new GameSession
        {
            QuizId = quiz.Id,
            HostId = userId,
            RoomCode = await GenerateRoomCode(),
            Status = GameStatus.Waiting
        };
        _db.GameSessions.Add(session);
        await _db.SaveChangesAsync();

        return Redirect($"/Host/{session.RoomCode}");
    }

    /// <summary>Удаление квиза (владелец/Admin), каскадно.</summary>
    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return NotFound();
        var authResult = await _auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded) return Forbid();

        _db.Quizzes.Remove(quiz);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Квиз удалён";
        return RedirectToPage("/Quizzes/Index");
    }

    private async Task<string> GenerateRoomCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var random = Random.Shared;
        while (true)
        {
            var code = new string(Enumerable.Range(0, 6).Select(_ => chars[random.Next(chars.Length)]).ToArray());
            if (!await _db.GameSessions.AnyAsync(s => s.RoomCode == code))
                return code;
        }
    }
}
