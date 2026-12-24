namespace StartupMinimizer.Core;

/// <summary>
/// Remembers what has been asked of each window, so that a program that is slow to obey, or
/// that puts its own window back up while it starts, is insisted with, and a user who opens a
/// window is not.
/// </summary>
/// <remarks>
/// A program still loading takes the command when it gets round to it, and one like WhatsApp
/// can bring its window back long after having opened it. Neither is told from the user by the
/// time alone: what tells them apart is whether anybody touched the mouse or the keyboard.
/// </remarks>
internal sealed class MinimizeAttempts(IWindowsEnvironment environment)
{
    /// <summary>However much time has gone by, a window is asked at least this many times.</summary>
    private const int FewestAttempts = 4;

    /// <summary>A program determined to stay up has to win sooner or later.</summary>
    private const int MostAttempts = 20;

    /// <summary>How long a window that has not gone down yet is asked to.</summary>
    private static readonly TimeSpan WaitsForTheFirstTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// For this long from its appearance a window coming back up is the program's doing, whatever
    /// the user is doing with the mouse in the meantime.
    /// </summary>
    private static readonly TimeSpan IsStarting = TimeSpan.FromSeconds(8);

    /// <summary>Input older than this is not what brought a window back up.</summary>
    private static readonly TimeSpan InputCounts = TimeSpan.FromSeconds(2);

    /// <summary>The time a busy program is given to obey before being asked again.</summary>
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(1);

    private readonly Dictionary<WindowHandle, Record> records = [];
    private readonly HashSet<WindowHandle> awaited = [];

    public bool Knows(WindowHandle window) => records.ContainsKey(window);

    public int MadeFor(WindowHandle window) => records.TryGetValue(window, out var record) ? record.Count : 0;

    /// <summary>Whether it was asked to minimize and what came of it is not known yet.</summary>
    public bool AwaitsAnswerFrom(WindowHandle window) => awaited.Contains(window);

    /// <summary>Forgets about the answers of windows that are no longer there to give one.</summary>
    public void StopAwaitingAllBut(IEnumerable<WindowHandle> windows) => awaited.IntersectWith(windows);

    public MinimizeOutcome Attempt(ObservedWindow window, bool opensMaximized)
    {
        var outcome = Judge(window, opensMaximized);

        if (outcome == MinimizeOutcome.Minimized)
        {
            awaited.Add(window.Handle);
        }
        else if (!IsTooSoonToAskAgain(window))
        {
            awaited.Remove(window.Handle);
        }

        return outcome;
    }

    private bool IsTooSoonToAskAgain(ObservedWindow window) =>
        !window.IsMinimized
        && records[window.Handle] is { IsTheUsers: false, Count: > 0 } record
        && environment.Now - record.Last < Between;

    private MinimizeOutcome Judge(ObservedWindow window, bool opensMaximized)
    {
        var now = environment.Now;

        if (!records.TryGetValue(window.Handle, out var record))
        {
            record = new Record(First: now, Last: now, Count: 0, WentDown: window.IsMinimized, IsTheUsers: false);
            records[window.Handle] = record;

            return window.IsMinimized ? MinimizeOutcome.AlreadyMinimized : Ask(window.Handle, record, opensMaximized);
        }

        if (window.IsMinimized)
        {
            records[window.Handle] = record with { WentDown = true };

            return record.Count == 0 ? MinimizeOutcome.AlreadyMinimized : MinimizeOutcome.AlreadyHandled;
        }

        if (record.IsTheUsers)
        {
            return MinimizeOutcome.ReopenedByUser;
        }

        if (record.WentDown && now - record.First > IsStarting && now - environment.LastUserInput < InputCounts)
        {
            records[window.Handle] = record with { IsTheUsers = true };

            return MinimizeOutcome.ReopenedByUser;
        }

        if (IsTooSoonToAskAgain(window))
        {
            return MinimizeOutcome.AlreadyHandled;
        }

        if (record.WentDown)
        {
            return record.Count < MostAttempts ? Ask(window.Handle, record, opensMaximized) : MinimizeOutcome.AlreadyHandled;
        }

        if (record.Count < FewestAttempts)
        {
            return Ask(window.Handle, record, opensMaximized);
        }

        // Asking again changes nothing when the reason is a matter of rights.
        if (environment.IsElevated(window.Handle))
        {
            return MinimizeOutcome.RefusedByElevatedProcess;
        }

        return record.Count < MostAttempts && now - record.First <= WaitsForTheFirstTime
            ? Ask(window.Handle, record, opensMaximized)
            : MinimizeOutcome.Refused;
    }

    private MinimizeOutcome Ask(WindowHandle window, Record record, bool opensMaximized)
    {
        environment.Minimize(window, opensMaximized);
        records[window] = record with { Count = record.Count + 1, Last = environment.Now };

        return MinimizeOutcome.Minimized;
    }

    private readonly record struct Record(DateTimeOffset First, DateTimeOffset Last, int Count, bool WentDown, bool IsTheUsers);
}
