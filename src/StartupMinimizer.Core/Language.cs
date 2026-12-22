namespace StartupMinimizer.Core;

/// <summary>A language the application speaks.</summary>
public enum Language
{
    English,
    Italian,
}

public static class Languages
{
    /// <summary>In the order they are offered.</summary>
    public static IReadOnlyList<Language> All { get; } = [Language.Italian, Language.English];

    /// <summary>The two letters that name it, in the settings and for Windows.</summary>
    public static string CodeOf(Language language) => language switch
    {
        Language.Italian => "it",
        _ => "en",
    };

    /// <returns><see langword="null" /> when it is not one the application speaks.</returns>
    public static Language? FromCode(string? code)
    {
        foreach (var language in All)
        {
            if (CodeOf(language).Equals(code, StringComparison.OrdinalIgnoreCase))
            {
                return language;
            }
        }

        return null;
    }
}
