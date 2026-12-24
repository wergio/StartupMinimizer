namespace StartupMinimizer.Core;

/// <summary>What the user decided about one program.</summary>
/// <param name="Name">What the user knows it as.</param>
/// <param name="Identity">How it was recognized when the decision was taken.</param>
/// <param name="EntryId">
/// The Startup entry the decision is about, or <see langword="null" /> when the user added the
/// program by hand.
/// </param>
/// <param name="IsEnabled">Whether its windows are to be minimized.</param>
/// <param name="OpensMaximized">
/// Whether they are to fill the screen when they are put back up, as some programs forget to.
/// </param>
public sealed record ProgramRule(string Name, ProgramIdentity Identity, string? EntryId, bool IsEnabled = true, bool OpensMaximized = true)
{
    /// <summary>What to watch, given the rules and what is going to start on this machine.</summary>
    /// <remarks>
    /// The entry has the last word on the identity, because an installer that moves a program
    /// rewrites it. The identity written in the rule is for when the entry is gone, or has not
    /// been read yet.
    /// </remarks>
    public static IReadOnlyList<WatchedProgram> Resolve(
        IEnumerable<ProgramRule> rules,
        IReadOnlyList<StartupEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(entries);

        return [.. rules.Where(rule => rule.IsEnabled).Select(rule =>
        {
            var entry = rule.EntryId is null ? null : entries.FirstOrDefault(candidate => candidate.HasId(rule.EntryId));

            return new WatchedProgram(
                rule.Name,
                entry?.Identity ?? rule.Identity,
                IsExpected: rule.EntryId is null || entry is { IsEnabled: true, IsMissing: false },
                rule.OpensMaximized);
        })];
    }

    /// <summary>What to watch before the entries have been read: every rule, as written.</summary>
    public static IReadOnlyList<WatchedProgram> AsWritten(IEnumerable<ProgramRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return [.. rules.Where(rule => rule.IsEnabled).Select(rule => new WatchedProgram(rule.Name, rule.Identity, OpensMaximized: rule.OpensMaximized))];
    }
}
