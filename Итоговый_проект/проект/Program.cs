using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using QuizLive.Authorization;
using QuizLive.Data;
using QuizLive.Hubs;
using QuizLive.Middleware;
using QuizLive.Models;
using QuizLive.Services;

var builder = WebApplication.CreateBuilder(args);

// ── EF Core + SQLite ───────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// ── ASP.NET Core Identity (cookie-схема для Razor Pages) ───────────
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
    {
        // Требования к паролю по ТЗ: минимум 6 символов, цифра обязательна
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        // Блокировка: 5 неудачных попыток → 15 минут
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ReturnUrlParameter = "ReturnUrl";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ── JWT (вторая схема — для REST API) ──────────────────────────────
builder.Services.AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

// ── Авторизация: ролевые и resource-based политики ─────────────────
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.AdminOnly, p => p.RequireRole("Admin"));
    options.AddPolicy(Policies.CanHostGame, p => p.RequireRole("Host", "Admin"));
    options.AddPolicy(Policies.CanCustomizeProfile, p => p.RequireRole("Author", "Admin"));
    // Resource-based: проверка владения ресурсом (свой AuthorizationHandler)
    options.AddPolicy(Policies.CanEditPack, p => p.Requirements.Add(new CanEditPackRequirement()));
    options.AddPolicy(Policies.CanEditQuiz, p => p.Requirements.Add(new CanEditQuizRequirement()));
});
builder.Services.AddSingleton<IAuthorizationHandler, CanEditPackHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, CanEditQuizHandler>();

// ── Антифоргери: глобальная защита POST + токен в заголовке X-CSRF-TOKEN ──
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services.AddRazorPages()
    .AddMvcOptions(options =>
    {
        // Все POST-формы (страницы и обработчики) проверяют антифоргери-токен.
        // API-контроллеры помечены [IgnoreAntiforgeryToken] — они на JWT, не на cookie.
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    });

builder.Services.AddControllers();

// ── SignalR + игровые сервисы ──────────────────────────────────────
builder.Services.AddSignalR();
builder.Services.AddSingleton<GameStateManager>();
builder.Services.AddSingleton<QuestionTimerService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<QuestionTimerService>());
builder.Services.AddScoped<TokenService>();

// ── Swagger с поддержкой JWT ───────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "QuizLive API",
        Version = "v1",
        Description = "REST API платформы квизов. Версии контрактов: /api/v1 и /api/v2 (v2 добавляет TotalQuestions)."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставьте JWT из POST /api/auth/login. Пример: eyJhbGciOi..."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
    var xmlPath = Path.Combine(AppContext.BaseDirectory, "QuizLive.xml");
    if (File.Exists(xmlPath)) options.IncludeXmlComments(xmlPath);
    options.ResolveConflictingActions(a => a.First());
});

var app = builder.Build();

// ── Seed: роли, админ, тестовые данные (в коде, идемпотентно) ──────
using (var scope = app.Services.CreateScope())
{
    await DbInitializer.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// CSP + security headers (X-Content-Type-Options, X-Frame-Options, Referrer-Policy)
app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();
app.MapHub<GameHub>("/hubs/game"); // хаб защищён [Authorize]

// Swagger доступен по /swagger (требование ТЗ)
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "QuizLive API v1/v2");
    options.DocumentTitle = "QuizLive API";
});

app.Run();
