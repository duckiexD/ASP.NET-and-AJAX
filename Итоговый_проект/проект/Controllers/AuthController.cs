using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QuizLive.Dtos;
using QuizLive.Models;
using QuizLive.Services;

namespace QuizLive.Controllers;

/// <summary>Аутентификация в REST API: выпуск JWT по e-mail и паролю.</summary>
[ApiController]
[Route("api/auth")]
[Route("api/v1/auth")]
[IgnoreAntiforgeryToken] // API защищён JWT (Bearer), cookie не используются → CSRF не применим
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly TokenService _tokenService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager,
        TokenService tokenService, ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _logger = logger;
    }

    /// <summary>Логин: проверка пароля и выпуск JWT (claims: ID, e-mail, роли; срок жизни 1 час).</summary>
    /// <remarks>Пример: POST /api/auth/login { "email": "admin@quizlive.local", "password": "Admin123!" }</remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Неверные учётные данные",
                Status = 401,
                Detail = "Пользователь с таким e-mail не найден или пароль неверен."
            });
        }

        // CheckPasswordSignInAsync — проверка пароля БЕЗ выпуска cookie (в отличие от PasswordSignInAsync)
        var check = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Аккаунт заблокирован",
                Status = 401,
                Detail = "Слишком много неудачных попыток. Повторите через 15 минут."
            });
        }
        if (!check.Succeeded)
        {
            return Unauthorized(new ProblemDetails
            {
                Title = "Неверные учётные данные",
                Status = 401,
                Detail = "Пользователь с таким e-mail не найден или пароль неверен."
            });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expires) = _tokenService.CreateToken(user, roles);
        _logger.LogInformation("API: выдан JWT для {Email}", user.Email);

        return Ok(new LoginResultDto(token, expires, user.Id, user.Email!, roles));
    }
}
