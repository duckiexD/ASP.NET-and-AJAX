using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Models;

namespace QuizLive.Pages;

/// <summary>Ввод кода комнаты → переход на экран игрока /Play/{roomCode}.</summary>
[Authorize]
public class JoinModel : PageModel
{
    private readonly AppDbContext _db;

    public JoinModel(AppDbContext db) => _db = db;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Введите код комнаты")]
        [StringLength(10, MinimumLength = 4, ErrorMessage = "Код комнаты: от 4 до 10 символов")]
        [Display(Name = "Код комнаты")]
        public string RoomCode { get; set; } = string.Empty;
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var code = Input.RoomCode.Trim().ToUpperInvariant();
        var session = await _db.GameSessions.FirstOrDefaultAsync(s => s.RoomCode == code);
        if (session is null)
        {
            ModelState.AddModelError("Input.RoomCode", $"Комната {code} не найдена");
            return Page();
        }
        if (session.Status == GameStatus.Finished)
        {
            ModelState.AddModelError("Input.RoomCode", "Эта игра уже завершена");
            return Page();
        }

        return Redirect($"/Play/{code}");
    }
}
