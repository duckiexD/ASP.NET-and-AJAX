using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Dtos;
using QuizLive.Models;

namespace QuizLive.Controllers;

/// <summary>
/// Общая бизнес-логика API квизов для v1 и v2 (без маршрутов — маршруты задают наследники).
/// Обычный пользователь видит и редактирует только свои квизы, Admin — все.
/// </summary>
public abstract class QuizzesControllerBase : ControllerBase
{
    protected readonly AppDbContext Db;
    protected readonly IAuthorizationService Auth;

    protected QuizzesControllerBase(AppDbContext db, IAuthorizationService auth)
    {
        Db = db;
        Auth = auth;
    }

    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    protected bool IsAdmin => User.IsInRole("Admin");

    protected IQueryable<Quiz> AccessibleQuizzes()
    {
        var query = Db.Quizzes.Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).AsQueryable();
        return IsAdmin ? query : query.Where(q => q.HostId == UserId);
    }

    protected async Task<Quiz?> FindAccessibleQuiz(int id)
    {
        var quiz = await Db.Quizzes
            .Include(q => q.QuizPacks).ThenInclude(qp => qp.Pack).ThenInclude(p => p.Questions)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return null;
        return quiz.HostId == UserId || IsAdmin ? quiz : null;
    }

    protected static QuizPackItemDto MapPackItem(QuizPack qp) =>
        new(qp.PackId, qp.Pack.Title, qp.OrderIndex, qp.Pack.Questions.Count);

    /// <summary>Проверяет, что все паки существуют и доступны (свои или публичные).</summary>
    protected async Task<(List<QuestionPack>? Packs, string? Error)> ResolvePacks(List<int> packIds)
    {
        var distinct = packIds.Distinct().ToList();
        var packs = await Db.QuestionPacks
            .Where(p => distinct.Contains(p.Id))
            .Include(p => p.Questions)
            .ToListAsync();
        if (packs.Count != distinct.Count)
            return (null, "Один или несколько паков не найдены.");
        var forbidden = packs.FirstOrDefault(p => !p.IsPublic && p.AuthorId != UserId && !IsAdmin);
        if (forbidden is not null)
            return (null, $"Пак «{forbidden.Title}» приватный и принадлежит другому пользователю.");
        // сохраняем порядок, переданный клиентом
        return (distinct.Select(id => packs.First(p => p.Id == id)).ToList(), null);
    }

    protected async Task<IActionResult> CreateQuiz(CreateQuizDto dto)
    {
        if (!User.IsInRole("Host") && !IsAdmin)
            return StatusCode(403, new ProblemDetails { Title = "Недостаточно прав", Status = 403, Detail = "Создавать квизы могут только Host или Admin." });

        var (packs, error) = await ResolvePacks(dto.PackIds);
        if (error is not null)
            return BadRequest(new ProblemDetails { Title = "Ошибка сборки квиза", Status = 400, Detail = error });

        var quiz = new Quiz { HostId = UserId, Title = dto.Title, Category = dto.Category };
        for (var i = 0; i < packs!.Count; i++)
            quiz.QuizPacks.Add(new QuizPack { PackId = packs[i].Id, OrderIndex = i });

        Db.Quizzes.Add(quiz);
        await Db.SaveChangesAsync();
        await Db.Entry(quiz).Collection(q => q.QuizPacks).Query()
            .Include(qp => qp.Pack).ThenInclude(p => p.Questions).LoadAsync();
        return Created(quiz);
    }

    protected IActionResult Created(Quiz quiz)
    {
        var items = quiz.QuizPacks.OrderBy(x => x.OrderIndex).Select(MapPackItem).ToList();
        var total = quiz.QuizPacks.Sum(qp => qp.Pack.Questions.Count);
        // Location указывает на GET по id в той же версии API
        var location = $"{Request.Path}/{quiz.Id}";
        return Created(location, new { quiz.Id, quiz.Title, quiz.Category, quiz.HostId, quiz.CreatedAt, TotalQuestions = total, Packs = items });
    }

    protected async Task<IActionResult> UpdateQuiz(int id, UpdateQuizDto dto)
    {
        var quiz = await Db.Quizzes.Include(q => q.QuizPacks)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return NotFound();

        var authResult = await Auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded) return Forbid();

        quiz.Title = dto.Title;
        quiz.Category = dto.Category;

        if (dto.PackIds is not null)
        {
            var (packs, error) = await ResolvePacks(dto.PackIds);
            if (error is not null)
                return BadRequest(new ProblemDetails { Title = "Ошибка сборки квиза", Status = 400, Detail = error });

            Db.QuizPacks.RemoveRange(quiz.QuizPacks);
            quiz.QuizPacks.Clear();
            for (var i = 0; i < packs!.Count; i++)
                quiz.QuizPacks.Add(new QuizPack { QuizId = quiz.Id, PackId = packs[i].Id, OrderIndex = i });
        }

        await Db.SaveChangesAsync();
        return NoContent();
    }

    protected async Task<IActionResult> DeleteQuiz(int id)
    {
        var quiz = await Db.Quizzes.FirstOrDefaultAsync(q => q.Id == id);
        if (quiz is null) return NotFound();

        var authResult = await Auth.AuthorizeAsync(User, quiz, Policies.CanEditQuiz);
        if (!authResult.Succeeded) return Forbid();

        Db.Quizzes.Remove(quiz); // каскад: QuizPacks, GameSessions, PlayerResponses
        await Db.SaveChangesAsync();
        return NoContent();
    }
}
