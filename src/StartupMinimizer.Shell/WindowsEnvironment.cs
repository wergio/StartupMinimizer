using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// The operating system on the shell side of the seam: it reads windows, reports the ones that
/// appear, passes the minimize command on, and answers for the time. It decides nothing.
/// </summary>
/// <remarks>
/// Listening belongs to one thread, which must have a message loop: the system hook is delivered
/// through the queue of the thread that installed it, and only that thread can take it down.
/// Everything else can be asked from any.
/// </remarks>
internal sealed partial class WindowsEnvironment : IWindowsEnvironment, IDisposable
{
    /// <summary>
    /// Kept in a field because Windows holds nothing but its address: collected, the next event
    /// would land in freed memory.
    /// </summary>
    private readonly WinEventCallback onWindowShown;

    /// <summary>Longer than a program that is not busy takes to answer.</summary>
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(150);

    private const int LooksForAnAnswer = 20;

    private readonly Lazy<DateTimeOffset> sessionLogonTime;

    /// <summary>The windows that have been told to minimize and have not answered yet.</summary>
    private readonly ConcurrentDictionary<nint, bool> beingMinimized = [];

    private Action<ObservedWindow>? windowAppeared;
    private nint hook;

    /// <param name="simulatesLogon">Whether to answer that the logon happened now.</param>
    public WindowsEnvironment(bool simulatesLogon)
    {
        onWindowShown = (_, _, window, objectId, childId, _, _) => OnWindowShown(window, objectId, childId);

        var started = DateTimeOffset.Now;
        sessionLogonTime = new(() => simulatesLogon ? started : ReadSessionLogonTime() ?? ProcessStartTime());
    }

    /// <summary>The hook is installed for exactly as long as somebody listens.</summary>
    public event Action<ObservedWindow>? WindowAppeared
    {
        add
        {
            windowAppeared += value;

            if (hook == 0)
            {
                // Should this fail, the periodic look at the windows still finds them, later.
                hook = SetWinEventHook(EventObjectShown, EventObjectShown, 0, onWindowShown, 0, 0, OutOfContext | SkipOwnProcess);
            }
        }

        remove
        {
            windowAppeared -= value;

            if (windowAppeared is null)
            {
                Unhook();
            }
        }
    }

    /// <summary>
    /// A window was minimized only in name, and is about to be taken off the screen. Raised on a
    /// thread of its own.
    /// </summary>
    public event Action<WindowHandle>? LeftOnScreen;

    /// <summary>
    /// A minimized window that would have opened smaller will fill the screen. Raised on a thread
    /// of its own.
    /// </summary>
    public event Action<WindowHandle>? MadeToOpenMaximized;

    public DateTimeOffset Now => DateTimeOffset.Now;

    public DateTimeOffset SessionLogonTime => sessionLogonTime.Value;

    public DateTimeOffset LastUserInput
    {
        get
        {
            var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };

            // Counted in milliseconds since the start of Windows, on 32 bits that wrap around.
            return GetLastInputInfo(ref input)
                ? Now - TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.Time))
                : Now;
        }
    }

    public IReadOnlyList<ObservedWindow> TopLevelWindows()
    {
        var handles = new List<nint>(256);

        // Nothing else happens in the callback: an exception there would cross a native frame.
        EnumWindows(
            (window, _) =>
            {
                handles.Add(window);
                return true;
            },
            state: 0);

        return [.. handles.Select(Describe)];
    }

    /// <remarks>
    /// The command that waits for an answer goes ahead of what the program still has to do; the
    /// asynchronous one queues behind it, and with a program that is loading that was measured
    /// as 3 seconds instead of 40 milliseconds. Since the answer may take long, or never come,
    /// it is waited for on a thread of its own, one at most for each window.
    /// </remarks>
    public void Minimize(WindowHandle window, bool opensMaximized)
    {
        if (!beingMinimized.TryAdd(window.Value, true))
        {
            return;
        }

        var hasAnswered = new ManualResetEventSlim();

        InBackground("Minimize", () =>
        {
            _ = ShowWindow(window.Value, ShowWindowMinimize);

            if (opensMaximized)
            {
                MakeOpenMaximized(window);
            }

            beingMinimized.TryRemove(window.Value, out _);
            hasAnswered.Set();
        });

        InBackground("Take off the screen", () => TakeOffTheScreen(window, hasAnswered));
    }

    /// <remarks>
    /// Windows marks a window as minimized at once, but moves it away only when its program
    /// answers: one busy loading, as WhatsApp is for long, leaves it in full view in the meantime.
    /// The move left pending can be made from here, to the very place where Windows keeps minimized
    /// windows, as long as the program is not asked for its opinion first.
    /// </remarks>
    private void TakeOffTheScreen(WindowHandle window, ManualResetEventSlim hasAnswered)
    {
        for (var look = 0; look < LooksForAnAnswer; look++)
        {
            if (hasAnswered.Wait(BetweenLooks))
            {
                return;
            }

            if (IsIconic(window.Value) && GetWindowRect(window.Value, out var place) && place.Left > MinimizedPlace / 2)
            {
                LeftOnScreen?.Invoke(window);

                // Looked at again, because moving a window just put back up would lose it.
                if (IsIconic(window.Value))
                {
                    _ = SetWindowPos(window.Value, 0, MinimizedPlace, MinimizedPlace, 0, 0, OnlyMoveWithoutAsking);
                }

                return;
            }
        }
    }

    /// <remarks>
    /// Every minimized window remembers whether it was maximized, and that is all that changes: it
    /// stays minimized, and the size it has when not maximized stays the one it had.
    /// </remarks>
    private void MakeOpenMaximized(WindowHandle window)
    {
        var placement = new Placement { Size = (uint)Marshal.SizeOf<Placement>() };

        // Somebody may have put it back up in the meantime.
        if (!IsIconic(window.Value)
            || !GetWindowPlacement(window.Value, ref placement)
            || (placement.Flags & PlacementRestoresMaximized) != 0)
        {
            return;
        }

        placement.Flags = PlacementRestoresMaximized;
        placement.ShowCommand = ShowWindowMinimizedNoActivate;

        if (SetWindowPlacement(window.Value, ref placement))
        {
            MadeToOpenMaximized?.Invoke(window);
        }
    }

    private static void InBackground(string name, ThreadStart work) =>
        new Thread(work) { IsBackground = true, Name = name }.Start();

    public bool IsElevated(WindowHandle window)
    {
        _ = GetWindowThreadProcessId(window.Value, out var processId);

        return ProcessElevation.Of(processId);
    }

    /// <summary>What every running process says about the program it belongs to.</summary>
    public static IReadOnlyList<WindowIdentity> RunningProcesses()
    {
        var ids = new uint[4096];

        if (!EnumProcesses(ids, (uint)(ids.Length * sizeof(uint)), out var size))
        {
            return [];
        }

        return [.. ids.Take((int)(size / sizeof(uint)))
            .Select(id => new WindowIdentity(ProcessImagePath.Of(id), ProcessAppId: AppIdOfProcess(id)))
            .Where(process => process.ProgramPath is not null)
            .Distinct()];
    }

    /// <summary>What is written on the title bar of a window.</summary>
    public static string TitleOf(WindowHandle window)
    {
        var text = new char[256];
        var length = GetWindowText(window.Value, text, text.Length);

        return new string(text, 0, length);
    }

    public void Dispose()
    {
        windowAppeared = null;
        Unhook();
    }

    private void Unhook()
    {
        if (hook != 0 && UnhookWinEvent(hook))
        {
            hook = 0;
        }
    }

    /// <remarks>
    /// The event is raised for every menu, scrollbar and child control too: whatever costs
    /// nothing to turn away goes first.
    /// </remarks>
    private void OnWindowShown(nint window, int objectId, int childId)
    {
        if (window == 0 || objectId != 0 || childId != 0 || GetAncestor(window, AncestorRoot) != window)
        {
            return;
        }

        windowAppeared?.Invoke(Describe(window));
    }

    private static ObservedWindow Describe(nint window)
    {
        var isVisible = IsWindowVisible(window);
        var owner = GetWindow(window, GetWindowOwner);

        return new ObservedWindow(
            new WindowHandle(window),
            // Who it belongs to costs the opening of a process, and most of the windows of a
            // session are invisible and stay that way.
            isVisible ? IdentityOf(window) : new WindowIdentity(null),
            isVisible,
            // Windows gives an invisible owner to every window kept off the taskbar, which does
            // not make a dialog of it.
            IsDialog: owner != 0 && IsWindowVisible(owner),
            HasTaskbarButton(window, owner),
            IsIconic(window),
            IsPlaceholder: isVisible && IsPlaceholder(window),
            CanBeMaximized: (GetWindowLongPtr(window, Style) & StyleMaximizeBox) != 0);
    }

    /// <remarks>
    /// Judged by the size it has when it is not minimized. Such a window is born with no size at
    /// all, but once minimized it says it has the one of a title bar.
    /// </remarks>
    private static bool IsPlaceholder(nint window)
    {
        var placement = new Placement { Size = (uint)Marshal.SizeOf<Placement>() };

        return GetWindowPlacement(window, ref placement)
            && placement.NormalBottom - placement.NormalTop
                <= Math.Max(GetSystemMetrics(MinimumWindowHeight), GetSystemMetrics(MinimizedWindowHeight));
    }

    /// <summary>The rule the taskbar itself applies.</summary>
    private static bool HasTaskbarButton(nint window, nint owner)
    {
        var style = GetWindowLongPtr(window, ExtendedStyle);

        return (style & ExtendedStyleAppWindow) != 0 || (owner == 0 && (style & ExtendedStyleToolWindow) == 0);
    }

    private static WindowIdentity IdentityOf(nint window)
    {
        _ = GetWindowThreadProcessId(window, out var processId);

        return new WindowIdentity(ProcessImagePath.Of(processId), AppIdOfWindow(window), AppIdOfProcess(processId));
    }

    private static string? AppIdOfProcess(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, inheritHandle: false, processId);

        if (process == 0)
        {
            return null;
        }

        try
        {
            var text = new char[512];
            var length = (uint)text.Length;

            // An ordinary program answers with an error, which is how it says it has none. The
            // length comes back with the terminator.
            return GetApplicationUserModelId(process, ref length, text) == 0 ? new string(text, 0, (int)length - 1) : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static string? AppIdOfWindow(nint window)
    {
        var storeId = typeof(IPropertyStore).GUID;

        if (SHGetPropertyStoreForWindow(window, ref storeId, out var store) != 0)
        {
            return null;
        }

        try
        {
            var key = AppUserModelIdKey;

            if (store.GetValue(ref key, out var value) != 0)
            {
                return null;
            }

            var text = value.Kind == VariantUnicodeString ? Marshal.PtrToStringUni(value.Pointer) : null;
            _ = PropVariantClear(ref value);

            return text;
        }
        finally
        {
            _ = Marshal.ReleaseComObject(store);
        }
    }

    private static DateTimeOffset? ReadSessionLogonTime()
    {
        if (!WTSQuerySessionInformation(0, CurrentSession, SessionInformationClass, out var information, out var length))
        {
            return null;
        }

        try
        {
            var logonTime = length < SessionInformationLength ? 0 : Marshal.ReadInt64(information, LogonTimeOffset);

            return logonTime > 0 ? DateTimeOffset.FromFileTime(logonTime) : null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
        finally
        {
            WTSFreeMemory(information);
        }
    }

    /// <summary>
    /// When the session does not say: right for a start at logon, and never too early.
    /// </summary>
    private static DateTimeOffset ProcessStartTime()
    {
        using var self = Process.GetCurrentProcess();

        return new DateTimeOffset(self.StartTime);
    }
}
