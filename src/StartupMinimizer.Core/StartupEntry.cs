namespace StartupMinimizer.Core;

/// <summary>One program Windows starts by itself at logon, as found on this machine now.</summary>
/// <param name="Source">Where the entry is written.</param>
/// <param name="Name">The name it has there, which survives an update of the program.</param>
/// <param name="Target">What it launches.</param>
/// <param name="Identity">
/// How the windows of the program are recognized, or <see langword="null" /> when what the
/// entry launches does not say whose windows will open.
/// </param>
/// <param name="IsEnabled">Whether Windows is going to act on it at the next logon.</param>
/// <param name="RunsElevated">
/// Whether it is started as administrator: its windows then refuse to be minimized by an
/// application that is not.
/// </param>
/// <param name="IsMissing">
/// Whether what it launches is not there any more, as uninstallers often leave things.
/// </param>
public sealed record StartupEntry(
    StartupSource Source,
    string Name,
    LaunchTarget Target,
    ProgramIdentity? Identity,
    bool IsEnabled,
    bool RunsElevated = false,
    bool IsMissing = false)
{
    /// <summary>What names the entry from one logon to the next.</summary>
    public string Id => $"{Source}:{Name}";

    /// <summary>
    /// Whether its windows can be both recognized and minimized by this application, which does
    /// not run as administrator.
    /// </summary>
    public bool CanBeMinimized => Identity is not null && !RunsElevated;

    /// <summary>
    /// Whether it is of the kind that works out of sight: the tasks products keep in a folder
    /// of their own are updaters and helpers, the ones a user creates are not in any.
    /// </summary>
    public bool IsLikelyBackground => Source == StartupSource.ScheduledTask && Name.LastIndexOf('\\') > 0;

    public bool HasId(string id) => Id.Equals(id, StringComparison.OrdinalIgnoreCase);
}
