using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages.Quizzes;

/// <summary>Каталог квизов — серверный рендеринг, поиск по названию.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    public List<Quiz> Quizzes { get; set; } = new();
    public string? Search { get; set; }

    public async Task OnGetAsync(string? q)
    {
        Search = q;
        var query = _db.Quizzes
            .Include(x => x.Host)
            .Include(x => x.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => EF.Functions.Like(x.Title, $"%{q}%"));

        Quizzes = await query.OrderByDescending(x => x.CreatedAt).ToListAsync();
    }
}
