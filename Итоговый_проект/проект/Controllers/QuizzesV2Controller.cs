using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizLive.Data;
using QuizLive.Dtos;

namespace QuizLive.Controllers;

/// <summary>
/// CRUD квизов, версия контракта v2.
/// ОТЛИЧИЕ ОТ v1: в контракт добавлено поле TotalQuestions — суммарное
/// количество вопросов во всех паках квиза (клиенту не нужно считать самому).
/// </summary>
[ApiController]
[Route("api/v2/quizzes")]
[Authorize(AuthenticationSchemes = "Bearer")]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
public class QuizzesV2Controller : QuizzesControllerBase
{
    public QuizzesV2Controller(AppDbContext db, IAuthorizationService auth) : base(db, auth) { }

    /// <summary>Список квизов v2 — с полем TotalQuestions.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<QuizDtoV2>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetList()
    {
        var quizzes = await AccessibleQuizzes()
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();
        var dtos = quizzes.Select(q => new QuizDtoV2(q.Id, q.Title, q.Category, q.HostId, q.CreatedAt,
            q.QuizPacks.Sum(qp => qp.Pack.Questions.Count),
            q.QuizPacks.OrderBy(x => x.OrderIndex).Select(MapPackItem).ToList())).ToList();
        return Ok(dtos);
    }

    /// <summary>Квиз по id (контракт v2 — с TotalQuestions).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(QuizDtoV2), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var quiz = await FindAccessibleQuiz(id);
        if (quiz is null) return NotFound();
        return Ok(new QuizDtoV2(quiz.Id, quiz.Title, quiz.Category, quiz.HostId, quiz.CreatedAt,
            quiz.QuizPacks.Sum(qp => qp.Pack.Questions.Count),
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
