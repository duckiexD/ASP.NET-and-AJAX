using Microsoft.EntityFrameworkCore;
using QuizLive.Data;

namespace QuizLive.Services;

public record ScoreEntry(string UserId, string Nickname, string Color, int Score, int Rank);

/// <summary>
/// Подсчёт очков: лидерборд строится запросом GroupBy по UserId + Sum(PointsEarned)
/// из таблицы PlayerResponse (как указано в проектировании).
/// </summary>
public static class ScoreCalculator
{
    /// <summary>Очки за ответ: базовые + бонус за скорость (до 50%), 0 за неверный.</summary>
    public static int CalculatePoints(int basePoints, bool isCorrect, double elapsedSeconds, int timeLimitSeconds)
    {
        if (!isCorrect) return 0;
        var speedFraction = Math.Clamp(1.0 - elapsedSeconds / timeLimitSeconds, 0, 1);
        return basePoints + (int)Math.Round(basePoints * 0.5 * speedFraction);
    }

    public static async Task<List<ScoreEntry>> BuildLeaderboardAsync(AppDbContext db, RoomState room)
    {
        // Группировка ответов по игроку и сумма очков — один SQL-запрос с GROUP BY
        var scores = await db.PlayerResponses
            .Where(r => r.GameSessionId == room.GameSessionId)
            .GroupBy(r => r.UserId)
            .Select(g => new { UserId = g.Key, Score = g.Sum(r => r.PointsEarned) })
            .OrderByDescending(x => x.Score)
            .ToListAsync();

        var userIds = scores.Select(s => s.UserId).ToList();
        var users = await db.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UserName, u.NicknameColor })
            .ToDictionaryAsync(u => u.Id);

        var result = new List<ScoreEntry>();
        for (var i = 0; i < scores.Count; i++)
        {
            var s = scores[i];
            // Ник берём из комнаты (актуальный), иначе из БД
            var nickname = room.Players.TryGetValue(s.UserId, out var p) ? p.Nickname
                : users.TryGetValue(s.UserId, out var u) ? u.UserName ?? "Игрок" : "Игрок";
            var color = room.Players.TryGetValue(s.UserId, out var p2) ? p2.Color
                : users.TryGetValue(s.UserId, out var u2) ? u2.NicknameColor : "default";
            result.Add(new ScoreEntry(s.UserId, nickname, color, s.Score, i + 1));
        }

        // Игроки без ответов тоже в таблице (с 0 очков)
        foreach (var p in room.Players.Values.Where(p => !p.IsHost && !scores.Any(s => s.UserId == p.UserId)))
            result.Add(new ScoreEntry(p.UserId, p.Nickname, p.Color, 0, result.Count + 1));

        return result;
    }
}
