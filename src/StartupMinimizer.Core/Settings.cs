using System.Text.Json;
using System.Text.Json.Serialization;

namespace StartupMinimizer.Core;

/// <summary>Everything the user decided.</summary>
public sealed partial record Settings
{
    public const int ShortestSeconds = 30;
    public const int LongestSeconds = 900;

    public static Settings Default { get; } = new();

    public IReadOnlyList<ProgramRule> Rules { get; init; } = [];

    /// <summary>After how long from the logon the watch ends, whoever is still awaited.</summary>
    public int LongestWatchSeconds { get; init; } = 180;

    /// <summary>Whether this application starts at logon.</summary>
    public bool StartsAtLogon { get; init; } = true;

    /// <summary>The language of the interface, or <see langword="null" /> for the one of Windows.</summary>
    public Language? Language { get; init; }

    /// <summary>The Startup entries that were there the last time the user saved.</summary>
    public IReadOnlyList<string> KnownEntries { get; init; } = [];

    /// <summary>The Startup entries the user was already told about since then.</summary>
    public IReadOnlyList<string> AnnouncedEntries { get; init; } = [];

    /// <summary>
    /// The programs seen with a window at least once, by identity. It is something observed and
    /// not decided, and it is what tells a program closed to the notification area from one
    /// that never has a window.
    /// </summary>
    public IReadOnlyList<string> SeenWithWindows { get; init; } = [];

    /// <summary>
    /// The entries whose programs had no window left at the end of the last logon that was
    /// watched. Observed as well, and made anew each time.
    /// </summary>
    public IReadOnlyList<string> WithoutWindowsAtLogon { get; init; } = [];

    public TimeSpan LongestWatch => TimeSpan.FromSeconds(LongestWatchSeconds);

    /// <summary>The language to speak.</summary>
    /// <param name="windowsLanguage">The two letters of the language Windows is in.</param>
    public Language LanguageOn(string windowsLanguage) =>
        Language ?? Languages.FromCode(windowsLanguage) ?? Core.Language.English;

    /// <summary>
    /// The active entries that appeared since the user last chose, and that can be chosen.
    /// </summary>
    public IEnumerable<StartupEntry> NewAmong(IEnumerable<StartupEntry> entries) =>
        entries.Where(entry => entry.IsEnabled && entry.CanBeMinimized && !entry.IsMissing && !entry.IsLikelyBackground
            && !KnownEntries.Contains(entry.Id, StringComparer.OrdinalIgnoreCase));

    public bool HasShownWindows(ProgramIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        return SeenWithWindows.Contains(identity.Key, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// These settings with the programs the windows belong to remembered; the very same object
    /// when there is nothing new to remember.
    /// </summary>
    public Settings Remembering(IEnumerable<StartupEntry> entries, IReadOnlyCollection<WindowIdentity> windows)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(windows);

        var seen = entries
            .Select(entry => entry.Identity)
            .OfType<ProgramIdentity>()
            .Where(identity => !HasShownWindows(identity) && windows.Any(identity.Matches))
            .Select(identity => identity.Key)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return seen.Count == 0 ? this : this with { SeenWithWindows = [.. SeenWithWindows, .. seen] };
    }

    /// <summary>These settings with what a whole logon has shown.</summary>
    /// <param name="entries">What was there to start.</param>
    /// <param name="windows">The windows that were left when the logon was over.</param>
    /// <remarks>
    /// The windows left and not all the ones that opened: a program that lives beside the clock
    /// often shows a splash screen first. For the same reason a program that left none is no
    /// longer taken for one that has windows, whatever was believed before.
    /// </remarks>
    public Settings RememberingLogon(IReadOnlyList<StartupEntry> entries, IReadOnlyCollection<WindowIdentity> windows)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(windows);

        var without = entries
            .Where(entry => entry is { IsEnabled: true, Identity: { } identity } && !windows.Any(identity.Matches))
            .ToList();

        var remembering = Remembering(entries, windows);

        return remembering with
        {
            SeenWithWindows = [.. remembering.SeenWithWindows
                .Except(without.Select(entry => entry.Identity!.Key), StringComparer.OrdinalIgnoreCase)],
            WithoutWindowsAtLogon = [.. without.Select(entry => entry.Id).Distinct(StringComparer.OrdinalIgnoreCase)],
        };
    }

    /// <summary>These settings with what was observed taken from others.</summary>
    public Settings WithObservationsOf(Settings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return this with
        {
            SeenWithWindows = other.SeenWithWindows,
            WithoutWindowsAtLogon = other.WithoutWindowsAtLogon,
        };
    }

    public string ToJson() => JsonSerializer.Serialize(
        new Document(
            Version: 1,
            LongestWatchSeconds,
            StartsAtLogon,
            Language is { } language ? Languages.CodeOf(language) : null,
            [.. Rules.Select(rule => new RuleDocument(rule.Name, rule.Identity.Key, rule.EntryId, rule.IsEnabled, rule.OpensMaximized))],
            [.. KnownEntries],
            [.. AnnouncedEntries],
            [.. SeenWithWindows],
            [.. WithoutWindowsAtLogon]),
        JsonContext.Default.Document);

    /// <returns><see langword="null" /> when the text is not a settings file.</returns>
    /// <remarks>
    /// A rule that cannot be understood is left out rather than taking the others with it.
    /// </remarks>
    public static Settings? FromJson(string text)
    {
        Document? document;

        try
        {
            document = JsonSerializer.Deserialize(text, JsonContext.Default.Document);
        }
        catch (JsonException)
        {
            return null;
        }

        return document is null ? null : new Settings
        {
            LongestWatchSeconds = Math.Clamp(document.LongestWatchSeconds, ShortestSeconds, LongestSeconds),
            StartsAtLogon = document.StartsAtLogon,
            Language = Languages.FromCode(document.Language),
            Rules = [.. (document.Rules ?? [])
                .Select(rule => ProgramIdentity.FromKey(rule.Identity) is { } identity
                    ? new ProgramRule(rule.Name ?? identity.Key, identity, rule.Entry, rule.Enabled, rule.OpensMaximized ?? true)
                    : null)
                .OfType<ProgramRule>()],
            KnownEntries = document.KnownEntries ?? [],
            AnnouncedEntries = document.AnnouncedEntries ?? [],
            SeenWithWindows = document.SeenWithWindows ?? [],
            WithoutWindowsAtLogon = document.WithoutWindowsAtLogon ?? [],
        };
    }

    internal sealed record Document(
        int Version,
        int LongestWatchSeconds,
        bool StartsAtLogon,
        string? Language,
        RuleDocument[]? Rules,
        string[]? KnownEntries,
        string[]? AnnouncedEntries,
        string[]? SeenWithWindows,
        string[]? WithoutWindowsAtLogon);

    /// <param name="OpensMaximized">Missing in the files written before it could be chosen.</param>
    internal sealed record RuleDocument(string? Name, string? Identity, string? Entry, bool Enabled, bool? OpensMaximized);

    [JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(Document))]
    internal sealed partial class JsonContext : JsonSerializerContext;
}
