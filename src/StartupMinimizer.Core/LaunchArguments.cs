namespace StartupMinimizer.Core;

/// <summary>What the command line of this application can say.</summary>
/// <param name="Origin">Who started it.</param>
/// <param name="SimulatesLogon">
/// Whether to behave as if the logon had happened now, to see a watch at work without logging
/// off and on again.
/// </param>
public sealed record LaunchArguments(LaunchOrigin Origin, bool SimulatesLogon)
{
    /// <summary>Written in the scheduled task, and nowhere else.</summary>
    public const string SystemLaunch = "--autostart";

    public const string SimulatedLogon = "--simulate-logon";

    /// <summary>
    /// Whether this run is there for a logon. One the user starts is there for the settings,
    /// however recent the logon: the windows open by then may well be the user's.
    /// </summary>
    public bool IsForALogon => Origin == LaunchOrigin.System || SimulatesLogon;

    public static LaunchArguments Read(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return new LaunchArguments(
            arguments.Contains(SystemLaunch, StringComparer.OrdinalIgnoreCase) ? LaunchOrigin.System : LaunchOrigin.User,
            arguments.Contains(SimulatedLogon, StringComparer.OrdinalIgnoreCase));
    }
}
