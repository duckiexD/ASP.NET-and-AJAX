using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages;

/// <summary>Главная: серверный рендеринг последних квизов из БД (без AJAX).</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    public List<Quiz> LatestQuizzes { get; set; } = new();
    public int QuizCount { get; set; }
    public int PackCount { get; set; }
    public int GameCount { get; set; }

    public async Task OnGetAsync()
    {
        // Данные уже есть в HTML при загрузке страницы — классический Razor-рендеринг
        LatestQuizzes = await _db.Quizzes
            .Include(q => q.Host)
            .Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .OrderByDescending(q => q.CreatedAt) // использует индекс по CreatedAt
            .Take(6)
            .ToListAsync();

        QuizCount = await _db.Quizzes.CountAsync();
        PackCount = await _db.QuestionPacks.CountAsync(p => p.IsPublic);
        GameCount = await _db.GameSessions.CountAsync();
    }
}
