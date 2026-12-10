using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuizLive.Models;

namespace QuizLive.Data;

/// <summary>
/// Seed данных В КОДЕ (не в миграции): роли, пользователи (включая админа),
/// паки с вопросами/ответами, квизы, игровые сессии и ответы игроков.
/// Идемпотентен: повторный запуск ничего не дублирует.
/// </summary>
public static class DbInitializer
{
    public static readonly string[] Roles = { "Player", "Author", "Host", "Admin" };

    public const string AdminEmail = "admin@quizlive.local";
    public const string AdminPassword = "Admin123!";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        await db.Database.MigrateAsync();

        // ── 1. Роли ────────────────────────────────────────────────
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Создана роль {Role}", role);
            }
        }

        // ── 2. Пользователи ────────────────────────────────────────
        var admin = await EnsureUser(userManager, AdminEmail, AdminPassword,
            "Администратор Платформы", "admin", "Admin", "purple");
        var host = await EnsureUser(userManager, "host@quizlive.local", "Host123!",
            "Виктор Ведущий", "host", "Host", "blue");
        var author = await EnsureUser(userManager, "author@quizlive.local", "Author123!",
            "Анна Авторова", "author", "Author", "green");
        var player = await EnsureUser(userManager, "player@quizlive.local", "Player123!",
            "Пётр Игроков", "player", "Player", "default");
        var player2 = await EnsureUser(userManager, "player2@quizlive.local", "Player123!",
            "Мария Игрова", "maria", "Player", "default");

        if (await db.QuestionPacks.AnyAsync())
        {
            logger.LogInformation("Seed данных уже загружен — пропуск");
            return;
        }

        // ── 3. Паки вопросов (4 пака × 3–4 вопроса × 4 ответа) ─────
        var pack1 = new QuestionPack
        {
            AuthorId = author.Id, Title = "Общие знания", Category = "Эрудиция", IsPublic = true,
            Questions =
            {
                MakeQuestion("Столица Австралии?", 100, 0, ("Канберра", true), ("Сидней", false), ("Мельбурн", false), ("Перт", false)),
                MakeQuestion("Сколько планет в Солнечной системе?", 100, 1, ("8", true), ("7", false), ("9", false), ("10", false)),
                MakeQuestion("Какой элемент обозначается символом O?", 100, 2, ("Кислород", true), ("Золото", false), ("Осмий", false), ("Олово", false)),
                MakeQuestion("В каком году человек впервые полетел в космос?", 150, 3, ("1961", true), ("1957", false), ("1965", false), ("1969", false)),
            }
        };
        var pack2 = new QuestionPack
        {
            AuthorId = author.Id, Title = "Наука и природа", Category = "Наука", IsPublic = true,
            Questions =
            {
                MakeQuestion("Самое глубокое озеро в мире?", 100, 0, ("Байкал", true), ("Танганьика", false), ("Каспийское море", false), ("Виктория", false)),
                MakeQuestion("Какой газ преобладает в атмосфере Земли?", 100, 1, ("Азот", true), ("Кислород", false), ("Углекислый газ", false), ("Аргон", false)),
                MakeQuestion("Сколько костей у взрослого человека?", 150, 2, ("206", true), ("180", false), ("250", false), ("300", false)),
                MakeQuestion("Приблизительная скорость света?", 150, 3, ("300 000 км/с", true), ("150 000 км/с", false), ("30 000 км/с", false), ("3 000 000 км/с", false)),
            }
        };
        var pack3 = new QuestionPack
        {
            AuthorId = host.Id, Title = "Кино и сериалы", Category = "Кино", IsPublic = true,
            Questions =
            {
                MakeQuestion("Кто снял «Титаник» (1997)?", 100, 0, ("Джеймс Кэмерон", true), ("Стивен Спилберг", false), ("Кристофер Нолан", false), ("Ридли Скотт", false)),
                MakeQuestion("Как зовут главного героя «Матрицы»?", 100, 1, ("Нео", true), ("Морфеус", false), ("Тринити", false), ("Агент Смит", false)),
                MakeQuestion("Сколько фильмов в основной саге «Звёздные войны»?", 150, 2, ("9", true), ("6", false), ("8", false), ("12", false)),
                MakeQuestion("Из какого сериала фраза «Зима близко»?", 100, 3, ("Игра престолов", true), ("Во все тяжкие", false), ("Друзья", false), ("Шерлок", false)),
            }
        };
        var pack4 = new QuestionPack
        {
            AuthorId = player.Id, Title = "Мой приватный пак", Category = "Разное", IsPublic = false,
            Questions =
            {
                MakeQuestion("Сколько будет 7 × 8?", 100, 0, ("56", true), ("54", false), ("48", false), ("64", false)),
                MakeQuestion("Какой цвет получится при смешении синего и жёлтого?", 100, 1, ("Зелёный", true), ("Оранжевый", false), ("Фиолетовый", false), ("Коричневый", false)),
                MakeQuestion("Столица Японии?", 100, 2, ("Токио", true), ("Киото", false), ("Осака", false), ("Сеул", false)),
            }
        };
        db.QuestionPacks.AddRange(pack1, pack2, pack3, pack4);
        await db.SaveChangesAsync();

        // ── 4. Квизы (связь M:N с паками через QuizPack) ────────────
        var quiz1 = new Quiz
        {
            HostId = host.Id, Title = "Большой квиз эрудитов", Category = "Эрудиция",
            QuizPacks = { new QuizPack { PackId = pack1.Id, OrderIndex = 0 }, new QuizPack { PackId = pack2.Id, OrderIndex = 1 } }
        };
        var quiz2 = new Quiz
        {
            HostId = host.Id, Title = "Кино-вечер", Category = "Кино",
            QuizPacks = { new QuizPack { PackId = pack3.Id, OrderIndex = 0 } }
        };
        var quiz3 = new Quiz
        {
            HostId = admin.Id, Title = "Микс от админа", Category = "Разное",
            QuizPacks = { new QuizPack { PackId = pack1.Id, OrderIndex = 0 }, new QuizPack { PackId = pack3.Id, OrderIndex = 1 } }
        };
        db.Quizzes.AddRange(quiz1, quiz2, quiz3);
        await db.SaveChangesAsync();

        // ── 5. Игровые сессии (2 завершённые + 1 в лобби) ──────────
        var session1 = new GameSession { QuizId = quiz1.Id, HostId = host.Id, RoomCode = "DEMO01", Status = GameStatus.Finished, CreatedAt = DateTime.UtcNow.AddDays(-2) };
        var session2 = new GameSession { QuizId = quiz2.Id, HostId = host.Id, RoomCode = "DEMO02", Status = GameStatus.Finished, CreatedAt = DateTime.UtcNow.AddDays(-1) };
        var session3 = new GameSession { QuizId = quiz3.Id, HostId = admin.Id, RoomCode = "DEMO03", Status = GameStatus.Waiting, CreatedAt = DateTime.UtcNow.AddHours(-1) };
        db.GameSessions.AddRange(session1, session2, session3);
        await db.SaveChangesAsync();

        // ── 6. Ответы игроков в завершённых играх ──────────────────
        var q1 = pack1.Questions.OrderBy(q => q.OrderIndex).ToList();
        var q3 = pack3.Questions.OrderBy(q => q.OrderIndex).ToList();
        var responses = new List<PlayerResponse>();
        for (var i = 0; i < 3; i++)
        {
            var question = q1[i];
            var answers = question.Answers.ToList();
            var correct = answers.First(a => a.IsCorrect);
            var wrong = answers.First(a => !a.IsCorrect);
            responses.Add(new PlayerResponse { GameSessionId = session1.Id, UserId = player.Id, QuestionId = question.Id, AnswerId = correct.Id, PointsEarned = question.Points + 30, AnsweredAt = session1.CreatedAt.AddMinutes(i + 1) });
            responses.Add(new PlayerResponse { GameSessionId = session1.Id, UserId = player2.Id, QuestionId = question.Id, AnswerId = i == 1 ? wrong.Id : correct.Id, PointsEarned = i == 1 ? 0 : question.Points + 10, AnsweredAt = session1.CreatedAt.AddMinutes(i + 1).AddSeconds(20) });
        }
        var firstMovie = q3[0];
        responses.Add(new PlayerResponse { GameSessionId = session2.Id, UserId = player.Id, QuestionId = firstMovie.Id, AnswerId = firstMovie.Answers.First(a => a.IsCorrect).Id, PointsEarned = 120, AnsweredAt = session2.CreatedAt.AddMinutes(1) });
        db.PlayerResponses.AddRange(responses);
        await db.SaveChangesAsync();

        logger.LogInformation("Seed загружен: {Packs} пака, {Quizzes} квиза, {Sessions} сессии, {Responses} ответов",
            await db.QuestionPacks.CountAsync(), await db.Quizzes.CountAsync(),
            await db.GameSessions.CountAsync(), await db.PlayerResponses.CountAsync());
    }

    private static Question MakeQuestion(string text, int points, int order, params (string Text, bool Correct)[] answers)
    {
        var q = new Question { Text = text, Points = points, OrderIndex = order };
        foreach (var (t, c) in answers)
            q.Answers.Add(new Answer { Text = t, IsCorrect = c });
        return q;
    }

    private static async Task<AppUser> EnsureUser(UserManager<AppUser> userManager,
        string email, string password, string fullName, string nickname, string role, string color)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                UserName = nickname,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                NicknameColor = color
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Не удалось создать seed-пользователя {email}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
