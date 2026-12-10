using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Dtos;

namespace QuizLive.Controllers;

/// <summary>CRUD квизов, версия контракта v1.</summary>
[ApiController]
[Route("api/v1/quizzes")]
[Authorize(AuthenticationSchemes = "Bearer")]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
public class QuizzesV1Controller : QuizzesControllerBase
{
    public QuizzesV1Controller(AppDbContext db, IAuthorizationService auth) : base(db, auth) { }

    /// <summary>Список квизов v1: свои (Admin — все).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<QuizDtoV1>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList()
    {
        var quizzes = await AccessibleQuizzes()
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();
        var dtos = quizzes.Select(q => new QuizDtoV1(q.Id, q.Title, q.Category, q.HostId, q.CreatedAt,
            q.QuizPacks.OrderBy(x => x.OrderIndex).Select(MapPackItem).ToList())).ToList();
        return Ok(dtos);
    }

    /// <summary>Квиз по id (контракт v1 — без TotalQuestions).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(QuizDtoV1), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var quiz = await FindAccessibleQuiz(id);
        if (quiz is null) return NotFound();
        return Ok(new QuizDtoV1(quiz.Id, quiz.Title, quiz.Category, quiz.HostId, quiz.CreatedAt,
            quiz.QuizPacks.OrderBy(x => x.OrderIndex).Select(MapPackItem).ToList()));
    }

    /// <summary>Создать квиз (роль Host/Admin). 201 + Location.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Create([FromBody] CreateQuizDto dto) => CreateQuiz(dto);

    /// <summary>Обновить квиз (владелец/Admin). 204.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Update(int id, [FromBody] UpdateQuizDto dto) => UpdateQuiz(id, dto);

    /// <summary>Удалить квиз каскадно (владелец/Admin). 204.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Delete(int id) => DeleteQuiz(id);
}
