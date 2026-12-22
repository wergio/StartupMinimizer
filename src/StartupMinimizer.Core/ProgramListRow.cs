namespace StartupMinimizer.Core;

/// <summary>One line of the list the user chooses from.</summary>
/// <param name="Entry">The Startup entry, unless the program was added by hand or is gone.</param>
/// <param name="Rule">What the user decided about it, if anything.</param>
/// <param name="IsNew">Whether it appeared since the user last chose.</param>
/// <param name="HasShownWindows">Whether it has ever been seen with a window.</param>
/// <param name="WasWithoutWindowsAtLogon">Whether it had none left at the end of the last logon.</param>
public sealed record ProgramListRow(
    StartupEntry? Entry,
    ProgramRule? Rule,
    bool IsNew,
    bool HasShownWindows = false,
    bool WasWithoutWindowsAtLogon = false)
{
    /// <summary>What it was doing when the list was last made.</summary>
    public ProgramPresence Presence { get; init; } = ProgramPresence.Unknown;

    /// <summary>
    /// Whether it does its work without windows, at most with an icon beside the clock: there is
    /// nothing to minimize.
    /// </summary>
    /// <remarks>
    /// Running without a window is not enough to say so, because a program closed to the
    /// notification area looks the same: one that has ever shown a window is not of this kind.
    /// </remarks>
    public bool IsBackgroundOnly =>
        Entry is not null && !HasShownWindows && Presence is { IsRunning: true, Windows: 0 };

    /// <summary>
    /// Whether it left no window at the last logon, nor was it seen with one since: it may well
    /// start, do its work and leave, which afterwards looks like never having started.
    /// </summary>
    public bool OpensNothingAtLogon =>
        Entry is not null && WasWithoutWindowsAtLogon && !HasShownWindows && Presence.Windows == 0;

    public ProgramIdentity? Identity => Entry?.Identity ?? Rule?.Identity;

    public bool IsChosen => Rule is { IsEnabled: true };

    public bool CanBeChosen => Entry?.CanBeMinimized ?? true;

    /// <summary>
    /// Whether it can stay out of sight: turned off, gone, or of a kind that has no windows.
    /// </summary>
    public bool IsSecondary => !IsChosen && Entry is { } entry
        && (!entry.IsEnabled || !entry.CanBeMinimized || entry.IsMissing || entry.IsLikelyBackground
            || IsBackgroundOnly || OpensNothingAtLogon);

    public static IReadOnlyList<ProgramListRow> Build(IReadOnlyList<StartupEntry> entries, Settings settings)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(settings);

        // Nobody has chosen anything yet: everything is new, and saying so of each says nothing.
        var newIds = settings.KnownEntries.Count == 0
            ? []
            : settings.NewAmong(entries).Select(entry => entry.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var ofEntries = entries.Select(entry => new ProgramListRow(
            entry,
            settings.Rules.FirstOrDefault(rule => rule.EntryId is { } id && entry.HasId(id)),
            newIds.Contains(entry.Id),
            entry.Identity is { } identity && settings.HasShownWindows(identity),
            settings.WithoutWindowsAtLogon.Contains(entry.Id, StringComparer.OrdinalIgnoreCase)));

        // Added by hand, or about an entry that is no longer there and may come back.
        var ofRules = settings.Rules
            .Where(rule => rule.EntryId is not { } id || !entries.Any(entry => entry.HasId(id)))
            .Select(rule => new ProgramListRow(Entry: null, rule, IsNew: false));

        return [.. ofEntries, .. ofRules];
    }
}
