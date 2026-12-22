namespace StartupMinimizer.Core;

/// <summary>What was decided about a window.</summary>
public enum MinimizeOutcome
{
    /// <summary>No chosen program recognizes it.</summary>
    NotWatched,

    /// <summary>A dialog, an invisible window, or one with no place on the taskbar.</summary>
    NotEligible,

    /// <summary>
    /// Its program finished starting some time ago: this window is one the user opened.
    /// </summary>
    OpenedLater,

    /// <summary>The command to minimize it has just been given.</summary>
    Minimized,

    /// <summary>It was minimized before anybody asked.</summary>
    AlreadyMinimized,

    /// <summary>It has been dealt with, and whatever happens to it now is somebody's choice.</summary>
    AlreadyHandled,

    /// <summary>It came back up while the user was at the mouse or keyboard: it is theirs.</summary>
    ReopenedByUser,

    /// <summary>It never obeyed, and nothing says why.</summary>
    Refused,

    /// <summary>It never obeyed, and its program runs as administrator.</summary>
    RefusedByElevatedProcess,
}

/// <param name="Window">The window as it was read.</param>
/// <param name="Outcome">What was decided.</param>
/// <param name="Attempts">How many times it has been asked to minimize so far.</param>
public sealed record WindowOutcome(ObservedWindow Window, MinimizeOutcome Outcome, int Attempts);
