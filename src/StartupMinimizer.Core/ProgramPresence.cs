namespace StartupMinimizer.Core;

/// <summary>What a program is doing at this moment.</summary>
/// <param name="IsRunning">
/// Whether it is running, or <see langword="null" /> when that cannot be told: a web
/// application has no process of its own, only the one of its browser.
/// </param>
/// <param name="Open">How many of its windows are on screen.</param>
/// <param name="Minimized">How many are minimized.</param>
public sealed record ProgramPresence(bool? IsRunning, int Open, int Minimized)
{
    public static ProgramPresence Unknown { get; } = new(IsRunning: null, Open: 0, Minimized: 0);

    public int Windows => Open + Minimized;

    /// <param name="identity">The program.</param>
    /// <param name="windows">The windows there are.</param>
    /// <param name="processes">What the running processes say about themselves.</param>
    public static ProgramPresence Of(
        ProgramIdentity? identity,
        IReadOnlyList<ObservedWindow> windows,
        IReadOnlyList<WindowIdentity> processes)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(processes);

        if (identity is null)
        {
            return Unknown;
        }

        var own = windows.Where(window => window.IsEligible && identity.Matches(window.Identity)).ToList();
        var minimized = own.Count(window => window.IsMinimized);

        return new ProgramPresence(
            own.Count > 0 ? true : identity is ProgramIdentity.WebApp ? null : processes.Any(identity.Matches),
            own.Count - minimized,
            minimized);
    }
}
