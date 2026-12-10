using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QuizLive.Models;

namespace QuizLive.Pages.Account;

/// <summary>Регистрация: классическая форма с серверной валидацией (Data Annotations + ModelState).</summary>
public class RegisterModel : PageModel
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;

    public RegisterModel(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Укажите e-mail")]
        [EmailAddress(ErrorMessage = "Некорректный e-mail")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите имя")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Имя: от 2 до 100 символов")]
        [Display(Name = "Полное имя")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Придумайте ник")]
        [StringLength(30, MinimumLength = 3, ErrorMessage = "Ник: от 3 до 30 символов")]
        [RegularExpression(@"^[a-zA-Zа-яА-ЯёЁ0-9_\-]+$", ErrorMessage = "Ник: буквы, цифры, _ и -")]
        [Display(Name = "Ник в игре")]
        public string Nickname { get; set; } = string.Empty;

        [Required(ErrorMessage = "Придумайте пароль")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Пароль: минимум 6 символов")]
        [DataType(DataType.Password)]
        [Display(Name = "Пароль")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Повторите пароль")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")]
        [Display(Name = "Повтор пароля")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var user = new AppUser
        {
            UserName = Input.Nickname,
            Email = Input.Email,
            FullName = Input.FullName,
            NicknameColor = "default"
        };

        var result = await _userManager.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, TranslateError(error));
            return Page();
        }

        // Базовая роль при регистрации — Player
        await _userManager.AddToRoleAsync(user, "Player");
        // Автоматический вход после регистрации
        await _signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToPage("/Index");
    }

    private static string TranslateError(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" => "Этот ник уже занят",
        "DuplicateEmail" => "Этот e-mail уже зарегистрирован",
        "PasswordRequiresDigit" => "Пароль должен содержать хотя бы одну цифру",
        "PasswordTooShort" => "Пароль слишком короткий (минимум 6 символов)",
        _ => error.Description
    };
}
