using System.Globalization;

namespace StartupMinimizer.Core;

/// <summary>What the user types to find a line of a list.</summary>
public static class TextFilter
{
    /// <summary>
    /// Whether every word typed is somewhere in the texts, in any order and without regard to
    /// case or accents. Nothing typed matches everything.
    /// </summary>
    public static bool Matches(string? typed, params IEnumerable<string?> texts)
    {
        var words = (typed ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var compare = CultureInfo.InvariantCulture.CompareInfo;

        return words.All(word => texts.Any(text => text is not null
            && compare.IndexOf(text, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));
    }
}
