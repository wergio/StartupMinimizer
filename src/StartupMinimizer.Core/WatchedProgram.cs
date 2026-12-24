namespace StartupMinimizer.Core;

/// <summary>A program whose windows are to be minimized while it starts.</summary>
/// <param name="Name">What the user knows it as.</param>
/// <param name="Identity">How its windows are recognized.</param>
/// <param name="IsExpected">
/// Whether it is going to start at this logon, so that the watch has to wait for it.
/// </param>
/// <param name="OpensMaximized">Whether its windows are to fill the screen when they are put back up.</param>
public sealed record WatchedProgram(string Name, ProgramIdentity Identity, bool IsExpected = true, bool OpensMaximized = true)
{
    /// <summary>Whether this window of the program is to fill the screen when it is put back up.</summary>
    public bool WantsMaximized(ObservedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        return OpensMaximized && window is { CanBeMaximized: true, IsPlaceholder: false };
    }
}
