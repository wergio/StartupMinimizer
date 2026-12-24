using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>Runs the watch on a thread that does nothing else.</summary>
/// <remarks>
/// The thread of the notification area cannot do it. Changing the icon waits for Explorer to
/// answer, and during a logon Explorer can take half a minute: in the field a watch sharing its
/// thread looked at no window for 28 seconds, while WhatsApp ignored the only command it got.
/// Nothing done here waits for another program.
/// </remarks>
internal sealed class Watch : IDisposable
{
    private const int LookEveryMilliseconds = 500;

    private readonly WindowsEnvironment environment;
    private readonly DiagnosticLog log;
    private readonly Thread thread;

    private SynchronizationContext? context;
    private WatchEngine? engine;
    private volatile IReadOnlyCollection<WindowIdentity> windowsLeft = [];
    private volatile WatchState state = new(IsOver: false, SawTheLogon: false, [], DateTimeOffset.MaxValue);
    private bool isStopped;

    public Watch(
        WindowsEnvironment environment,
        DiagnosticLog log,
        IReadOnlyList<WatchedProgram> programs,
        TimeSpan longestDuration,
        bool mayWatch)
    {
        this.environment = environment;
        this.log = log;

        using var isReady = new ManualResetEventSlim();

        thread = new Thread(() => Run(programs, longestDuration, mayWatch, isReady))
        {
            IsBackground = true,
            Name = "Watch",
            Priority = ThreadPriority.AboveNormal,
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        isReady.Wait();
    }

    /// <summary>How it is going, half a second ago at most.</summary>
    public WatchState State => state;

    /// <summary>The windows there were when it was over, whoever they belong to; none before.</summary>
    public IReadOnlyCollection<WindowIdentity> WindowsLeft => windowsLeft;

    public void Follow(IReadOnlyList<WatchedProgram> programs, TimeSpan longestDuration) =>
        OnItsThread(() => engine!.Follow(programs, longestDuration));

    public void Dispose()
    {
        if (isStopped)
        {
            return;
        }

        // The hook can only be taken down by the thread that installed it.
        OnItsThread(() =>
        {
            engine!.Dispose();
            Application.ExitThread();
        });

        isStopped = true;
        thread.Join();
    }

    private void Run(IReadOnlyList<WatchedProgram> programs, TimeSpan longestDuration, bool mayWatch, ManualResetEventSlim isReady)
    {
        using var ownContext = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(ownContext);
        context = ownContext;

        engine = new WatchEngine(environment, programs, longestDuration, mayWatch);
        engine.WindowConsidered += log.Record;

        state = engine.State;
        isReady.Set();

        using var timer = new System.Windows.Forms.Timer { Interval = LookEveryMilliseconds };
        timer.Tick += (_, _) => Look();
        timer.Start();

        Look();
        Application.Run();
    }

    private void Look()
    {
        engine!.TimeAdvanced();
        Publish();
    }

    private void Publish()
    {
        var wasOver = state.IsOver;
        var current = engine!.State;

        if (current.IsOver && !wasOver)
        {
            // Before the state, which is what the other thread looks at to know they are there.
            windowsLeft = [.. environment.TopLevelWindows().Where(window => window.IsEligible).Select(window => window.Identity).Distinct()];
        }

        state = current;

        if (current.IsOver && !wasOver)
        {
            if (state.StillAwaited.Count > 0)
            {
                log.Note(UiText.LogNotSeen(state.StillAwaited));
            }

            log.Note(UiText.LogOver);
        }
    }

    private void OnItsThread(Action action)
    {
        if (isStopped)
        {
            return;
        }

        context!.Send(
            _ =>
            {
                action();
                Publish();
            },
            null);
    }
}
