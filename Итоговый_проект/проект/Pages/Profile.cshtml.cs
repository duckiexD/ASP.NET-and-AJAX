using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Dtos;
using QuizLive.Models;

namespace QuizLive.Pages;

/// <summary>
/// Профиль: имя (классическая форма) + цвет ника (AJAX, политика CanCustomizeProfile).
/// Player, отправивший запрос на смену цвета, получит 403.
/// </summary>
[Authorize]
public class ProfileModel : PageModel
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public ProfileModel(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager,
        AppDbContext db, IAuthorizationService auth)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _auth = auth;
    }

    public AppUser CurrentUser { get; set; } = null!;
    public IList<string> Roles { get; set; } = new List<string>();
    public bool CanCustomize { get; set; }
    public int PackCount { get; set; }
    public int QuizCount { get; set; }
    public int GamesPlayed { get; set; }
    public int TotalPoints { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Укажите имя")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Имя: от 2 до 100 символов")]
        [Display(Name = "Полное имя")]
        public string FullName { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        await LoadStats(user);
        Input = new InputModel { FullName = user.FullName };
        return Page();
    }

    /// <summary>Классическая POST-форма: полное имя.</summary>
    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!ModelState.IsValid)
        {
            await LoadStats(user);
            return Page();
        }

        user.FullName = Input.FullName;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);
        TempData["Success"] = "Профиль сохранён";
        return RedirectToPage();
    }

    /// <summary>AJAX: смена цвета ника. Политика CanCustomizeProfile: Author/Admin, иначе 403.</summary>
    public async Task<IActionResult> OnPostChangeColorAsync([FromBody] ColorDto dto)
    {
        var authResult = await _auth.AuthorizeAsync(User, null, Policies.CanCustomizeProfile);
        if (!authResult.Succeeded)
            return new ObjectResult(new { message = "Менять цвет ника могут только Author или Admin (403)" }) { StatusCode = 403 };

        if (!NicknamePalette.IsValid(dto.Color))
            return BadRequest(new { message = "Недопустимый цвет" });

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return new ObjectResult(new { message = "Сессия истекла — войдите снова" }) { StatusCode = 401 };

        user.NicknameColor = dto.Color;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user); // обновляем claim nickname_color в cookie

        return new JsonResult(new { ok = true, color = dto.Color });
    }

    private async Task LoadStats(AppUser user)
    {
        CurrentUser = user;
        Roles = await _userManager.GetRolesAsync(user);
        CanCustomize = (await _auth.AuthorizeAsync(User, null, Policies.CanCustomizeProfile)).Succeeded;
        PackCount = await _db.QuestionPacks.CountAsync(p => p.AuthorId == user.Id);
        QuizCount = await _db.Quizzes.CountAsync(q => q.HostId == user.Id);
        GamesPlayed = await _db.PlayerResponses.Where(r => r.UserId == user.Id)
            .Select(r => r.GameSessionId).Distinct().CountAsync();
        TotalPoints = await _db.PlayerResponses.Where(r => r.UserId == user.Id).SumAsync(r => (int?)r.PointsEarned) ?? 0;
    }
}
