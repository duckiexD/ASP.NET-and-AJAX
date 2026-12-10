namespace QuizLive.Models;

/// <summary>
/// Палитра цветов ника. Храним ключ, а не HEX: цвет применяется CSS-классом,
/// что совместимо с CSP style-src 'self' (инлайн-стили запрещены).
/// </summary>
public static class NicknamePalette
{
    public static readonly string[] Allowed =
        { "default", "red", "orange", "yellow", "green", "cyan", "blue", "purple", "pink" };

    public static bool IsValid(string? color) => color is not null && Allowed.Contains(color);
}
