using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Dtos;
using QuizLive.Models;

namespace QuizLive.Controllers;

/// <summary>CRUD паков вопросов (REST API v1, защита JWT Bearer).</summary>
[ApiController]
[Route("api/v1/packs")]
[Authorize(AuthenticationSchemes = "Bearer")]
[IgnoreAntiforgeryToken] // JWT-схема, не cookie → антифоргери не нужен
[Produces("application/json")]
public class PacksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public PacksController(AppDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole("Admin");

    /// <summary>Список паков: публичные + свои. Admin видит все.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<PackListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList()
    {
        var query = _db.QuestionPacks.Include(p => p.Author).AsQueryable();
        if (!IsAdmin)
            query = query.Where(p => p.IsPublic || p.AuthorId == UserId);

        var packs = await query
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PackListItemDto(p.Id, p.Title, p.Category, p.IsPublic,
                p.AuthorId, p.Author.UserName!, p.Questions.Count, p.CreatedAt))
            .ToListAsync();
        return Ok(packs);
    }

    /// <summary>Пак целиком (вопросы + ответы). Доступ: публичный, свой или Admin.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PackDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var pack = await _db.QuestionPacks
            .Include(p => p.Author)
            .Include(p => p.Questions).ThenInclude(q => q.Answers)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (pack is null) return NotFound();
        if (!pack.IsPublic && pack.AuthorId != UserId && !IsAdmin) return NotFound();

        var dto = new PackDetailDto(pack.Id, pack.Title, pack.Category, pack.IsPublic,
            pack.AuthorId, pack.Author.UserName!, pack.CreatedAt,
            pack.Questions.OrderBy(q => q.OrderIndex)
                .Select(q => new QuestionDto(q.Id, q.Text, q.Points, q.OrderIndex,
                    q.Answers.Select(a => new AnswerDto(a.Id, a.Text, a.IsCorrect)).ToList()))
                .ToList());
        return Ok(dto);
    }

    /// <summary>Создать пак. Автор = UserId из claims токена (не из тела запроса).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PackListItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreatePackDto dto)
    {
        if (dto.IsPublic && !User.IsInRole("Author") && !IsAdmin)
            return StatusCode(403, new ProblemDetails { Title = "Недостаточно прав", Status = 403, Detail = "Публиковать паки могут только Author или Admin." });

        var pack = new QuestionPack
        {
            AuthorId = UserId, // ← из JWT claims
            Title = dto.Title,
            Category = dto.Category,
            IsPublic = dto.IsPublic
        };
        _db.QuestionPacks.Add(pack);
        await _db.SaveChangesAsync();

        var result = new PackListItemDto(pack.Id, pack.Title, pack.Category, pack.IsPublic,
            pack.AuthorId, User.Identity!.Name ?? "", 0, pack.CreatedAt);
        return CreatedAtAction(nameof(GetById), new { id = pack.Id }, result); // 201 + Location
    }

    /// <summary>Обновить пак (только автор или Admin — resource-based политика CanEditPack).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePackDto dto)
    {
        var pack = await _db.QuestionPacks.FirstOrDefaultAsync(p => p.Id == id);
        if (pack is null) return NotFound();

        var authResult = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
        if (!authResult.Succeeded) return Forbid();

        if (dto.IsPublic && !pack.IsPublic && !User.IsInRole("Author") && !IsAdmin)
            return StatusCode(403, new ProblemDetails { Title = "Недостаточно прав", Status = 403, Detail = "Публиковать паки могут только Author или Admin." });

        pack.Title = dto.Title;
        pack.Category = dto.Category;
        pack.IsPublic = dto.IsPublic;
        await _db.SaveChangesAsync();
        return NoContent(); // 204
    }

    /// <summary>Удалить пак. Каскадно удаляются вопросы и ответы (настроено в Fluent API).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(int id)
    {
        var pack = await _db.QuestionPacks.FirstOrDefaultAsync(p => p.Id == id);
        if (pack is null) return NotFound();

        var authResult = await _auth.AuthorizeAsync(User, pack, Policies.CanEditPack);
        if (!authResult.Succeeded) return Forbid();

        _db.QuestionPacks.Remove(pack); // каскад: Questions → Answers
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
