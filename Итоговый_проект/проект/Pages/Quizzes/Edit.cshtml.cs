using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Dtos;
using QuizLive.Models;

namespace QuizLive.Pages.Quizzes;

/// <summary>
/// Сборка квиза из паков (AJAX): добавление, удаление, изменение порядка.
/// Доступ — resource-based политика CanEditQuiz (владелец или Admin).
/// </summary>
[Authorize]
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public EditModel(AppDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public Quiz Quiz { get; set; } = null!;
    public List<QuestionPack> AvailablePacks { get; set; } = new();

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Название обязательно")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
        [Display(Name = "Название квиза")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите категорию")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Категория: от 2 до 50 символов")]
        [Display(Name = "Категория")]
        public string Category { get; set; } = string.Empty;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var quiz = await LoadQuiz(id);
        if (quiz is null) return NotFound();
        var authResult = await _auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded) return Forbid();

        Quiz = quiz;
        Input = new InputModel { Title = quiz.Title, Category = quiz.Category };
        AvailablePacks = await GetAvailablePacks(quiz);
        return Page();
    }

    /// <summary>Классическая форма: название/категория.</summary>
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var quiz = await LoadQuiz(id);
        if (quiz is null) return NotFound();
        var authResult = await _auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded) return Forbid();

        if (!ModelState.IsValid)
        {
            Quiz = quiz;
            AvailablePacks = await GetAvailablePacks(quiz);
            return Page();
        }

        quiz.Title = Input.Title;
        quiz.Category = Input.Category;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Квиз сохранён";
        return RedirectToPage(new { id });
    }

    /// <summary>AJAX: добавить пак в квиз (связь M:N через QuizPack).</summary>
    public async Task<IActionResult> OnPostAddPackAsync(int id, [FromBody] PackIdDto dto)
    {
        var (quiz, error) = await AuthorizeAjax(id);
        if (error is not null) return error;

        var pack = await _db.QuestionPacks.Include(p => p.Questions)
            .FirstOrDefaultAsync(p => p.Id == dto.PackId);
        if (pack is null) return NotFound(new { message = "Пак не найден" });
        if (!pack.IsPublic && pack.AuthorId != UserId && !User.IsInRole("Admin"))
            return new ObjectResult(new { message = "Этот пак приватный и принадлежит другому пользователю" }) { StatusCode = 403 };
        if (quiz!.QuizPacks.Any(qp => qp.PackId == dto.PackId))
            return BadRequest(new { message = "Этот пак уже в квизе" });
        if (pack.Questions.Count == 0)
            return BadRequest(new { message = "В паке нет вопросов" });

        var order = quiz.QuizPacks.Count == 0 ? 0 : quiz.QuizPacks.Max(x => x.OrderIndex) + 1;
        _db.QuizPacks.Add(new QuizPack { QuizId = quiz.Id, PackId = pack.Id, OrderIndex = order });
        await _db.SaveChangesAsync();

        return new JsonResult(new { ok = true, selected = await SelectedList(quiz.Id), available = await AvailableList(quiz) });
    }

    /// <summary>AJAX: убрать пак из квиза.</summary>
    public async Task<IActionResult> OnPostRemovePackAsync(int id, [FromBody] PackIdDto dto)
    {
        var (quiz, error) = await AuthorizeAjax(id);
        if (error is not null) return error;

        var link = quiz!.QuizPacks.FirstOrDefault(qp => qp.PackId == dto.PackId);
        if (link is null) return NotFound(new { message = "Пака нет в квизе" });

        _db.QuizPacks.Remove(link);
        await _db.SaveChangesAsync();
        await Reindex(quiz.Id);

        return new JsonResult(new { ok = true, selected = await SelectedList(quiz.Id), available = await AvailableList(quiz) });
    }

    /// <summary>AJAX: изменить порядок паков (вверх/вниз).</summary>
    public async Task<IActionResult> OnPostMovePackAsync(int id, [FromBody] MovePackDto dto)
    {
        var (quiz, error) = await AuthorizeAjax(id);
        if (error is not null) return error;

        var ordered = quiz!.QuizPacks.OrderBy(x => x.OrderIndex).ToList();
        var index = ordered.FindIndex(x => x.PackId == dto.PackId);
        if (index < 0) return NotFound(new { message = "Пака нет в квизе" });

        var target = dto.Direction == "up" ? index - 1 : index + 1;
        if (target < 0 || target >= ordered.Count)
            return BadRequest(new { message = "Дальше двигать некуда" });

        (ordered[index].OrderIndex, ordered[target].OrderIndex) = (ordered[target].OrderIndex, ordered[index].OrderIndex);
        await _db.SaveChangesAsync();

        return new JsonResult(new { ok = true, selected = await SelectedList(quiz.Id) });
    }

    private async Task<Quiz?> LoadQuiz(int id) =>
        await _db.Quizzes
            .Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .FirstOrDefaultAsync(q => q.Id == id);

    private async Task<List<QuestionPack>> GetAvailablePacks(Quiz quiz)
    {
        var selectedIds = quiz.QuizPacks.Select(qp => qp.PackId).ToList();
        return await _db.QuestionPacks
            .Include(p => p.Author)
            .Include(p => p.Questions)
            .Where(p => !selectedIds.Contains(p.Id) && p.Questions.Count > 0)
            .Where(p => p.IsPublic || p.AuthorId == UserId || User.IsInRole("Admin"))
            .OrderBy(p => p.Title)
            .ToListAsync();
    }

    private async Task<object> SelectedList(int quizId)
    {
        var links = await _db.QuizPacks
            .Where(x => x.QuizId == quizId)
            .OrderBy(x => x.OrderIndex)
            .Include(x => x.Pack).ThenInclude(p => p.Questions)
            .ToListAsync();
        return links.Select(x => new { packId = x.PackId, title = x.Pack.Title, questionCount = x.Pack.Questions.Count, orderIndex = x.OrderIndex });
    }

    private async Task<object> AvailableList(Quiz quiz)
    {
        var packs = await GetAvailablePacks(quiz);
        return packs.Select(p => new { packId = p.Id, title = p.Title, author = p.Author.UserName, questionCount = p.Questions.Count, isPublic = p.IsPublic });
    }

    private async Task Reindex(int quizId)
    {
        var links = await _db.QuizPacks.Where(x => x.QuizId == quizId).OrderBy(x => x.OrderIndex).ToListAsync();
        for (var i = 0; i < links.Count; i++) links[i].OrderIndex = i;
        await _db.SaveChangesAsync();
    }

    private async Task<(Quiz?, IActionResult?)> AuthorizeAjax(int id)
    {
        var quiz = await LoadQuiz(id);
        if (quiz is null) return (null, NotFound(new { message = "Квиз не найден" }));
        var authResult = await _auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded)
            return (null, new ObjectResult(new { message = "Редактировать квиз может только владелец или админ" }) { StatusCode = 403 });
        return (quiz, null);
    }
}
