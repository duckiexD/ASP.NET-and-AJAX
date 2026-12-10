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

namespace QuizLive.Pages.Packs;

/// <summary>
/// Редактирование пака. Доступ — resource-based политика CanEditPack (автор или Admin).
/// Вопросы добавляются/удаляются через AJAX с частичным обновлением DOM.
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

    public QuestionPack Pack { get; set; } = null!;
    public bool CanPublish { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Название обязательно")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Название: от 3 до 100 символов")]
        [Display(Name = "Название пака")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите категорию")]
        [StringLength(50, MinimumLength = 2, ErrorMessage = "Категория: от 2 до 50 символов")]
        [Display(Name = "Категория")]
        public string Category { get; set; } = string.Empty;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var pack = await LoadPack(id);
        if (pack is null) return NotFound();

        // Resource-based авторизация: IAuthorizationService + CanEditPack
        var authResult = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
        if (!authResult.Succeeded) return Forbid(); // 403 → AccessDenied

        Pack = pack;
        CanPublish = User.IsInRole("Author") || User.IsInRole("Admin");
        Input = new InputModel { Title = pack.Title, Category = pack.Category };
        return Page();
    }

    /// <summary>Классическая форма: название и категория (серверная валидация).</summary>
    public async Task<IActionResult> OnPostAsync(int id)
    {
        var pack = await LoadPack(id);
        if (pack is null) return NotFound();
        var authResult = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
        if (!authResult.Succeeded) return Forbid();

        if (!ModelState.IsValid)
        {
            Pack = pack;
            CanPublish = User.IsInRole("Author") || User.IsInRole("Admin");
            return Page();
        }

        pack.Title = Input.Title;
        pack.Category = Input.Category;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Пак сохранён";
        return RedirectToPage(new { id });
    }

    /// <summary>AJAX: добавить вопрос (изменение БД + частичное обновление DOM).</summary>
    public async Task<IActionResult> OnPostAddQuestionAsync(int id, [FromBody] AddQuestionDto dto)
    {
        var (pack, error) = await AuthorizeAjax(id);
        if (error is not null) return error;
        if (!ModelState.IsValid)
            return BadRequest(new { message = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)) });
        if (dto.Answers.Count(a => a.IsCorrect) != 1)
            return BadRequest(new { message = "Ровно один ответ должен быть правильным" });

        var question = new Question
        {
            PackId = pack!.Id,
            Text = dto.Text,
            Points = dto.Points,
            OrderIndex = pack.Questions.Count == 0 ? 0 : pack.Questions.Max(q => q.OrderIndex) + 1
        };
        foreach (var a in dto.Answers)
            question.Answers.Add(new Answer { Text = a.Text, IsCorrect = a.IsCorrect });

        _db.Questions.Add(question);
        await _db.SaveChangesAsync();

        return new JsonResult(new
        {
            ok = true,
            question = new
            {
                id = question.Id,
                text = question.Text,
                points = question.Points,
                answers = question.Answers.Select(a => new { id = a.Id, text = a.Text, isCorrect = a.IsCorrect })
            }
        });
    }

    /// <summary>AJAX: удалить вопрос (каскадно удаляются ответы).</summary>
    public async Task<IActionResult> OnPostDeleteQuestionAsync(int id, [FromBody] IdDto dto)
    {
        var (pack, error) = await AuthorizeAjax(id);
        if (error is not null) return error;

        var question = pack!.Questions.FirstOrDefault(q => q.Id == dto.Id);
        if (question is null) return NotFound(new { message = "Вопрос не найден в этом паке" });

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();
        return new JsonResult(new { ok = true, remaining = pack.Questions.Count - 1 });
    }

    /// <summary>AJAX: переключить публичность (только Author/Admin — иначе 403).</summary>
    public async Task<IActionResult> OnPostTogglePublicAsync(int id)
    {
        var (pack, error) = await AuthorizeAjax(id);
        if (error is not null) return error;

        if (!User.IsInRole("Author") && !User.IsInRole("Admin"))
            return new ObjectResult(new { message = "Публиковать паки могут только Author или Admin" }) { StatusCode = 403 };

        pack!.IsPublic = !pack.IsPublic;
        await _db.SaveChangesAsync();
        return new JsonResult(new { ok = true, isPublic = pack.IsPublic });
    }

    private async Task<QuestionPack?> LoadPack(int id) =>
        await _db.QuestionPacks
            .Include(p => p.Author)
            .Include(p => p.Questions).ThenInclude(q => q.Answers)
            .FirstOrDefaultAsync(p => p.Id == id);

    private async Task<(QuestionPack?, IActionResult?)> AuthorizeAjax(int id)
    {
        var pack = await LoadPack(id);
        if (pack is null) return (null, NotFound(new { message = "Пак не найден" }));
        var authResult = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
        if (!authResult.Succeeded)
            return (null, new ObjectResult(new { message = "Редактировать пак может только автор или админ" }) { StatusCode = 403 });
        return (pack, null);
    }
}
