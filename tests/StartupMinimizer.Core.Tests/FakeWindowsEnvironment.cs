namespace StartupMinimizer.Core.Tests;

/// <summary>A desktop made of declared windows, and a clock that moves when told to.</summary>
internal sealed class FakeWindowsEnvironment : IWindowsEnvironment
{
    private readonly Dictionary<WindowHandle, ObservedWindow> windows = [];
    private readonly HashSet<WindowHandle> elevated = [];

    public event Action<ObservedWindow>? WindowAppeared;

    public DateTimeOffset SessionLogonTime { get; } = new(2026, 12, 22, 19, 27, 37, TimeSpan.FromHours(1));

    public DateTimeOffset Now { get; private set; } = new(2026, 12, 22, 19, 27, 39, TimeSpan.FromHours(1));

    public DateTimeOffset LastUserInput { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>Whether programs are too busy to do as they are told.</summary>
    public bool IsBusy { get; set; }

    /// <summary>Every command given, in order.</summary>
    public List<WindowHandle> Commands { get; } = [];

    public bool IsListenedTo => WindowAppeared is not null;

    public IReadOnlyList<ObservedWindow> TopLevelWindows() => [.. windows.Values];

    /// <summary>The windows that will fill the screen when put back up.</summary>
    public HashSet<WindowHandle> MadeToOpenMaximized { get; } = [];

    public void Minimize(WindowHandle window, bool opensMaximized)
    {
        Commands.Add(window);

        if (opensMaximized)
        {
            MadeToOpenMaximized.Add(window);
        }

        if (!elevated.Contains(window) && !IsBusy)
        {
            windows[window] = windows[window] with { IsMinimized = true };
        }
    }

    public bool IsElevated(WindowHandle window) => elevated.Contains(window);

    public WindowHandle Open(
        string program,
        bool reported = true,
        bool isElevated = false,
        Func<ObservedWindow, ObservedWindow>? adjusted = null)
    {
        var handle = new WindowHandle(windows.Count + 1);
        var window = new ObservedWindow(handle, new WindowIdentity(program), true, false, true, false, CanBeMaximized: true);
        windows[handle] = adjusted?.Invoke(window) ?? window;

        if (isElevated)
        {
            elevated.Add(handle);
        }

        if (reported)
        {
            WindowAppeared?.Invoke(windows[handle]);
        }

        return handle;
    }

    public void Restore(WindowHandle window) => windows[window] = windows[window] with { IsMinimized = false };

    /// <summary>The user clicks on the taskbar.</summary>
    public void RestoreByHand(WindowHandle window)
    {
        LastUserInput = Now;
        Restore(window);
    }

    /// <summary>Time passes and nobody looks.</summary>
    public void Skip(double seconds) => Now += TimeSpan.FromSeconds(seconds);

    public bool IsMinimized(WindowHandle window) => windows[window].IsMinimized;

    /// <summary>Lets time pass the way the application lives it: a look every half second.</summary>
    public void Pass(double seconds, WatchEngine engine)
    {
        for (var elapsed = 0.0; elapsed < seconds; elapsed += 0.5)
        {
            Now += TimeSpan.FromSeconds(0.5);
            engine.TimeAdvanced();
        }
    }
}
