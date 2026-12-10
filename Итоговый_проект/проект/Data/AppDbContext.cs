using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using QuizLive.Models;

namespace QuizLive.Data;

/// <summary>
/// Контекст БД: Identity + 8 предметных таблиц.
/// Все настройки связей, индексов и ограничений — через Fluent API (OnModelCreating).
/// </summary>
public class AppDbContext : IdentityDbContext<AppUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<QuestionPack> QuestionPacks => Set<QuestionPack>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Answer> Answers => Set<Answer>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizPack> QuizPacks => Set<QuizPack>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<PlayerResponse> PlayerResponses => Set<PlayerResponse>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ── AppUser ────────────────────────────────────────────────
        builder.Entity<AppUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100);
            e.Property(u => u.NicknameColor).HasMaxLength(20);
        });

        // ── QuestionPack (1:M AppUser → QuestionPack) ──────────────
        builder.Entity<QuestionPack>(e =>
        {
            e.Property(p => p.Title).IsRequired().HasMaxLength(100);
            e.Property(p => p.Category).HasMaxLength(50);

            // ИНДЕКС 1: поиск в каталоге паков по названию
            e.HasIndex(p => p.Title);

            e.HasOne(p => p.Author)
                .WithMany(u => u.Packs)
                .HasForeignKey(p => p.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Question (1:M QuestionPack → Question) ─────────────────
        builder.Entity<Question>(e =>
        {
            e.Property(q => q.Text).IsRequired().HasMaxLength(500);

            // КАСКАД 1: удаление пака удаляет его вопросы
            e.HasOne(q => q.Pack)
                .WithMany(p => p.Questions)
                .HasForeignKey(q => q.PackId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Answer (1:M Question → Answer) ─────────────────────────
        builder.Entity<Answer>(e =>
        {
            // ОГРАНИЧЕНИЕ ДЛИНЫ (Fluent API, не атрибут)
            e.Property(a => a.Text).IsRequired().HasMaxLength(255);

            // КАСКАД 2: удаление вопроса удаляет варианты ответа
            e.HasOne(a => a.Question)
                .WithMany(q => q.Answers)
                .HasForeignKey(a => a.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Quiz (1:M AppUser → Quiz) ──────────────────────────────
        builder.Entity<Quiz>(e =>
        {
            // ОГРАНИЧЕНИЕ ДЛИНЫ (Fluent API)
            e.Property(q => q.Title).IsRequired().HasMaxLength(100);
            e.Property(q => q.Category).HasMaxLength(50);

            // ИНДЕКС 2: сортировка «последние квизы» на главной
            e.HasIndex(q => q.CreatedAt);

            e.HasOne(q => q.Host)
                .WithMany(u => u.Quizzes)
                .HasForeignKey(q => q.HostId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── QuizPack: M:N с СОСТАВНЫМ КЛЮЧОМ ───────────────────────
        builder.Entity<QuizPack>(e =>
        {
            // СОСТАВНОЙ ПЕРВИЧНЫЙ КЛЮЧ
            e.HasKey(x => new { x.QuizId, x.PackId });

            e.HasOne(x => x.Quiz)
                .WithMany(q => q.QuizPacks)
                .HasForeignKey(x => x.QuizId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Pack)
                .WithMany(p => p.QuizPacks)
                .HasForeignKey(x => x.PackId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── GameSession (1:M Quiz → GameSession) ───────────────────
        builder.Entity<GameSession>(e =>
        {
            e.Property(g => g.RoomCode).IsRequired().HasMaxLength(10);
            e.Property(g => g.Status).HasConversion<int>();

            // ИНДЕКС 3: УНИКАЛЬНЫЙ — быстрый поиск комнаты по коду
            e.HasIndex(g => g.RoomCode).IsUnique();

            e.HasOne(g => g.Quiz)
                .WithMany(q => q.GameSessions)
                .HasForeignKey(g => g.QuizId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(g => g.Host)
                .WithMany(u => u.GameSessions)
                .HasForeignKey(g => g.HostId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ── PlayerResponse ─────────────────────────────────────────
        builder.Entity<PlayerResponse>(e =>
        {
            // Один игрок — один ответ на вопрос в рамках игры
            e.HasIndex(r => new { r.GameSessionId, r.UserId, r.QuestionId }).IsUnique();

            e.HasOne(r => r.GameSession)
                .WithMany(g => g.PlayerResponses)
                .HasForeignKey(r => r.GameSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.User)
                .WithMany(u => u.PlayerResponses)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.Question)
                .WithMany(q => q.PlayerResponses)
                .HasForeignKey(r => r.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.Answer)
                .WithMany(a => a.PlayerResponses)
                .HasForeignKey(r => r.AnswerId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
