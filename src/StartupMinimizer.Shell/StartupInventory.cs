using System.Runtime.InteropServices;
using System.Security;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// Every program Windows starts by itself at the logon of this user, read from all the places
/// it can be told to. It is read again at each run, so what an update changed is already right.
/// </summary>
internal static class StartupInventory
{
    public static StartupInventoryReading Read()
    {
        var entries = new List<StartupEntry>();
        var problems = new List<string>();

        using var tasks = new ScheduledTasks();

        // A source that cannot be read must not hide the others.
        Collect(UiText.RunKeys, () => RunKeys.Read(), entries, problems);
        Collect(UiText.StartupFolders, () => StartupFolders.Read(tasks), entries, problems);
        Collect(UiText.ScheduledTasks, tasks.StartedAtLogon, entries, problems);
        Collect(UiText.PackagedApps, () => PackagedStartupTasks.Read(), entries, problems);

        return new StartupInventoryReading(entries, problems);
    }

    /// <summary>The identity of a target, with its path in the long form windows report.</summary>
    public static ProgramIdentity? IdentityOf(LaunchTarget target) =>
        ProgramIdentity.Of(target.Executable is { } path
            ? target with { Executable = ShortPathResolver.ToLongForm(PathText.Canonical(path)) }
            : target);

    private static void Collect(
        string source,
        Func<IEnumerable<StartupEntry>> read,
        List<StartupEntry> entries,
        List<string> problems)
    {
        try
        {
            entries.AddRange(read().Select(entry => entry with { IsMissing = IsMissing(entry.Target) }));
        }
        catch (Exception exception) when (IsAccessProblem(exception))
        {
            problems.Add($"{source}: {exception.Message}");
        }
    }

    /// <remarks>
    /// Only what is certainly not there: a file that cannot be looked at may well be started.
    /// </remarks>
    private static bool IsMissing(LaunchTarget target)
    {
        if (target.Executable is not { } path || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            _ = File.GetAttributes(path);
            return false;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (IsAccessProblem(exception) || exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>The ways Windows says no, as opposed to a defect of this application.</summary>
    public static bool IsAccessProblem(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException
            or COMException or InvalidCastException;
}

/// <param name="Entries">What was found.</param>
/// <param name="Problems">The sources that could not be read, and why.</param>
internal sealed record StartupInventoryReading(IReadOnlyList<StartupEntry> Entries, IReadOnlyList<string> Problems);
