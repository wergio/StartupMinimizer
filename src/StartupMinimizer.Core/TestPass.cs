namespace StartupMinimizer.Core;

/// <summary>
/// The «try it now» of the user: one look at the windows open at this moment, with the same
/// criteria as a watch and none of its memory.
/// </summary>
/// <param name="Asked">How many windows were asked to minimize.</param>
/// <param name="Elevated">
/// How many of those belong to a program running as administrator, and will not.
/// </param>
/// <param name="AlreadyMinimized">How many were minimized already.</param>
public sealed record TestPass(int Asked, int Elevated, int AlreadyMinimized)
{
    public static TestPass Run(IWindowsEnvironment environment, IReadOnlyList<WatchedProgram> programs)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(programs);

        var recognized = environment.TopLevelWindows()
            .Where(window => window.IsEligible && programs.Any(program => program.Identity.Matches(window.Identity)))
            .ToLookup(window => window.IsMinimized);

        var elevated = 0;

        foreach (var window in recognized[false])
        {
            // The first that recognizes it, as in a watch.
            environment.Minimize(window.Handle, programs.First(program => program.Identity.Matches(window.Identity)).WantsMaximized(window));
            elevated += environment.IsElevated(window.Handle) ? 1 : 0;
        }

        return new TestPass(recognized[false].Count(), elevated, recognized[true].Count());
    }
}
