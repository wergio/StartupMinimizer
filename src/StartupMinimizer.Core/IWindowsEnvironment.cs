namespace StartupMinimizer.Core;

/// <summary>
/// The only way the core reaches the operating system. Time is part of it: what is decided
/// here is mostly a matter of when, and a clock that can be moved by hand is what makes it
/// verifiable.
/// </summary>
public interface IWindowsEnvironment
{
    /// <summary>A top-level window has become visible.</summary>
    event Action<ObservedWindow>? WindowAppeared;

    DateTimeOffset Now { get; }

    /// <summary>When the user logged on, which is earlier than when this application started.</summary>
    DateTimeOffset SessionLogonTime { get; }

    /// <summary>When the mouse or the keyboard were last touched.</summary>
    DateTimeOffset LastUserInput { get; }

    IReadOnlyList<ObservedWindow> TopLevelWindows();

    /// <summary>Asks for the window to be minimized. Whether it was is seen by looking again.</summary>
    /// <param name="window">The window.</param>
    /// <param name="opensMaximized">Whether it is to fill the screen when the user puts it back up.</param>
    void Minimize(WindowHandle window, bool opensMaximized);

    /// <summary>Whether the window belongs to a program running as administrator.</summary>
    bool IsElevated(WindowHandle window);
}
