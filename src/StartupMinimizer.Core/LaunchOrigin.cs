namespace StartupMinimizer.Core;

/// <summary>
/// Who started the process. It is the one thing that tells two runs in the very same state
/// apart, and what decides who has the right to close them.
/// </summary>
/// <remarks>
/// The user is the first member, so an origin nobody set is a launch by the user. That is the
/// harmless way round: an autostart mistaken for a user leaves a process the user can see and
/// close, while a user mistaken for the autostart leaves a double click with no visible effect.
/// </remarks>
public enum LaunchOrigin
{
    /// <summary>
    /// The user in person: a double click, the Start menu, a shortcut. What was asked for has
    /// to be seen, and what the user opened stays open until the user closes it.
    /// </summary>
    User,

    /// <summary>
    /// The Windows autostart at logon. Nobody is looking: it gets out of the way on its own
    /// once it has nothing left to do, and puts nothing on screen while it works.
    /// </summary>
    System,
}
