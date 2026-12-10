using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages.Quizzes;

/// <summary>Создание квиза (роль Host/Admin). После создания — сборка из паков.</summary>
[Authorize(Policy = Policies.CanHostGame)]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;

    public CreateModel(AppDbContext db) => _db = db;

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

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var quiz = new Quiz
        {
            HostId = User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Title = Input.Title,
            Category = Input.Category
        };
        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync();

        return RedirectToPage("/Quizzes/Edit", new { id = quiz.Id });
    }
}
