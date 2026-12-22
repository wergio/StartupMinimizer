namespace StartupMinimizer.Core;

/// <summary>
/// Minimizes the windows of the Watched programs while they start, and knows when it is done.
/// </summary>
/// <remarks>
/// It has two inputs, a window appearing and time passing, and no clock of its own. Everything
/// happens on the thread that delivers them.
/// <para>
/// Each program is watched until it has <em>settled</em>: some time after the last window it
/// opened or put back up, what it opens is opened by the user. The watch is over when every program expected at this
/// logon has settled, or when the longest duration allowed has passed since the logon.
/// </para>
/// </remarks>
public sealed class WatchEngine : IDisposable
{
    /// <remarks>
    /// Long enough to sit through a splash screen and the window that follows it.
    /// </remarks>
    public static readonly TimeSpan SettlesAfter = TimeSpan.FromSeconds(20);

    /// <summary>
    /// A watch that ended before this, having perhaps nobody to follow, says nothing about the
    /// programs that opened no window.
    /// </summary>
    private static readonly TimeSpan LogonTakes = TimeSpan.FromSeconds(30);

    private readonly IWindowsEnvironment environment;
    private readonly bool mayWatch;
    private readonly MinimizeAttempts attempts;

    /// <summary>
    /// When each program last opened a window not seen before, or had to be asked again to keep
    /// one down, by identity.
    /// </summary>
    private readonly Dictionary<string, DateTimeOffset> lastActivity = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The program, by identity, of each window dealt with.</summary>
    private readonly Dictionary<WindowHandle, string> programOf = [];

    private IReadOnlyList<WatchedProgram> programs;
    private TimeSpan longestDuration;
    private DateTimeOffset? lastLook;
    private bool listening;
    private bool disposed;

    /// <param name="mayWatch">
    /// Whether this run is one that watches at all: a run started long after the logon never
    /// does, whatever is saved into it later.
    /// </param>
    public WatchEngine(
        IWindowsEnvironment environment,
        IReadOnlyList<WatchedProgram> programs,
        TimeSpan longestDuration,
        bool mayWatch)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(programs);

        this.environment = environment;
        this.programs = programs;
        this.longestDuration = longestDuration;
        this.mayWatch = mayWatch;
        attempts = new MinimizeAttempts(environment);

        ListenWhileWatching();
    }

    /// <summary>A window was judged, whichever way it reached the engine.</summary>
    public event Action<WindowOutcome>? WindowConsidered;

    /// <summary>Whether there is nothing left to wait for.</summary>
    public bool IsOver => !mayWatch || programs.Count == 0 || environment.Now >= Deadline || EveryExpectedProgramHasSettled;

    public bool IsWatching => !IsOver;

    /// <summary>The expected programs that have not opened a window yet.</summary>
    public IReadOnlyList<WatchedProgram> StillAwaited =>
        [.. programs.Where(program => program.IsExpected && !lastActivity.ContainsKey(program.Identity.Key))];

    public WatchState State => new(IsOver, SawTheLogon, [.. StillAwaited.Select(program => program.Name)]);

    private bool SawTheLogon => IsOver && lastLook >= environment.SessionLogonTime + LogonTakes;

    private DateTimeOffset Deadline => environment.SessionLogonTime + longestDuration;

    private bool EveryExpectedProgramHasSettled =>
        programs.Any(program => program.IsExpected)
        && programs.All(program => !program.IsExpected || HasSettled(program));

    /// <summary>Looks at every window there is. To be called often while the watch lasts.</summary>
    public void TimeAdvanced()
    {
        ListenWhileWatching();

        if (!IsWatching)
        {
            return;
        }

        var windows = environment.TopLevelWindows();
        lastLook = environment.Now;

        // A splash screen that has closed, or hidden, is not going to answer.
        attempts.StopAwaitingAllBut(windows.Where(window => window.IsEligible).Select(window => window.Handle));

        foreach (var window in windows)
        {
            Consider(window);
        }
    }

    /// <summary>What is watched, or for how long, has changed. What was done stays done.</summary>
    public void Follow(IReadOnlyList<WatchedProgram> watchedPrograms, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(watchedPrograms);

        programs = watchedPrograms;
        longestDuration = duration;

        ListenWhileWatching();
    }

    public void Dispose()
    {
        disposed = true;

        ListenWhileWatching();
    }

    private void OnWindowAppeared(ObservedWindow window)
    {
        if (IsWatching)
        {
            Consider(window);
        }
    }

    private void Consider(ObservedWindow window)
    {
        var outcome = Judge(window);

        WindowConsidered?.Invoke(new WindowOutcome(window, outcome, attempts.MadeFor(window.Handle)));
    }

    private MinimizeOutcome Judge(ObservedWindow window)
    {
        if (programs.FirstOrDefault(program => program.Identity.Matches(window.Identity)) is not { } program)
        {
            return MinimizeOutcome.NotWatched;
        }

        if (!window.IsEligible)
        {
            return MinimizeOutcome.NotEligible;
        }

        var isNew = !attempts.Knows(window.Handle);

        if (isNew && HasSettled(program))
        {
            return MinimizeOutcome.OpenedLater;
        }

        programOf[window.Handle] = program.Identity.Key;

        var outcome = attempts.Attempt(window);

        if (isNew || outcome == MinimizeOutcome.Minimized)
        {
            lastActivity[program.Identity.Key] = environment.Now;
        }

        return outcome;
    }

    /// <remarks>
    /// Time alone does not settle anything: if nobody looked at the windows for a while, what
    /// came of the last command is still to be seen.
    /// </remarks>
    private bool HasSettled(WatchedProgram program) =>
        lastActivity.TryGetValue(program.Identity.Key, out var last)
        && environment.Now - last >= SettlesAfter
        && !programOf.Any(window => attempts.AwaitsAnswerFrom(window.Key)
            && window.Value.Equals(program.Identity.Key, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Being told about every window that opens has a cost for the whole machine, and it is
    /// paid only while there is something to do with the answer.
    /// </summary>
    private void ListenWhileWatching()
    {
        var shouldListen = IsWatching && !disposed;

        if (shouldListen == listening)
        {
            return;
        }

        if (shouldListen)
        {
            environment.WindowAppeared += OnWindowAppeared;
        }
        else
        {
            environment.WindowAppeared -= OnWindowAppeared;
        }

        listening = shouldListen;
    }
}
