using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages.Packs;

/// <summary>Каталог паков: публичные + свои. Поиск по Title (использует индекс).</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public IndexModel(AppDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public List<QuestionPack> Packs { get; set; } = new();
    public Dictionary<int, bool> CanEdit { get; set; } = new();
    public string? Search { get; set; }

    public async Task OnGetAsync(string? q)
    {
        Search = q;
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var isAdmin = User.IsInRole("Admin");

        var query = _db.QuestionPacks.Include(p => p.Author).Include(p => p.Questions).AsQueryable();
        if (!isAdmin)
            query = query.Where(p => p.IsPublic || p.AuthorId == userId);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(p => EF.Functions.Like(p.Title, $"%{q}%")); // поиск по индексированному Title

        Packs = await query.OrderByDescending(p => p.CreatedAt).ToListAsync();

        // Кнопки редактирования — только тем, кому разрешает resource-based политика
        foreach (var pack in Packs)
        {
            var result = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
            CanEdit[pack.Id] = result.Succeeded;
        }
    }
}
