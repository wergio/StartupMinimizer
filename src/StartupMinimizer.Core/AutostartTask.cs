using System.Xml.Linq;

namespace StartupMinimizer.Core;

/// <summary>The scheduled task that starts this application at logon.</summary>
/// <remarks>
/// A task and not a <c>Run</c> key: Windows makes the keys wait, for more than twenty seconds in
/// the field, while a task starts within a second or two.
/// </remarks>
public static class AutostartTask
{
    public const string Name = "StartupMinimizer";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    /// <summary>Whether a registered task starts this application from where it no longer is.</summary>
    /// <param name="task">What the task does.</param>
    /// <param name="executablePath">Where this application is.</param>
    public static bool PointsElsewhere(ScheduledTaskDefinition task, string executablePath)
    {
        ArgumentNullException.ThrowIfNull(task);

        return !task.Launches.Any(launch =>
            string.Equals(launch.Executable, executablePath, StringComparison.OrdinalIgnoreCase));
    }

    /// <param name="executablePath">Where this application is.</param>
    /// <param name="userId">The SID of the user, who is the only one it starts for.</param>
    public static string Definition(string executablePath, string userId) => new XElement(
        Ns + "Task",
        new XAttribute("version", "1.2"),
        new XElement(Ns + "Triggers", new XElement(Ns + "LogonTrigger", new XElement(Ns + "UserId", userId))),
        new XElement(
            Ns + "Principals",
            new XElement(
                Ns + "Principal",
                new XAttribute("id", "Author"),
                new XElement(Ns + "UserId", userId),
                new XElement(Ns + "LogonType", "InteractiveToken"),
                new XElement(Ns + "RunLevel", "LeastPrivilege"))),
        new XElement(
            Ns + "Settings",
            new XElement(Ns + "MultipleInstancesPolicy", "IgnoreNew"),
            new XElement(Ns + "DisallowStartIfOnBatteries", false),
            new XElement(Ns + "StopIfGoingOnBatteries", false),
            new XElement(Ns + "ExecutionTimeLimit", "PT0S"),
            // Tasks run below normal priority unless they ask not to, and this one is racing
            // the windows of everything else that is starting.
            new XElement(Ns + "Priority", 4)),
        new XElement(
            Ns + "Actions",
            new XAttribute("Context", "Author"),
            new XElement(
                Ns + "Exec",
                new XElement(Ns + "Command", executablePath),
                new XElement(Ns + "Arguments", LaunchArguments.SystemLaunch)))).ToString();
}
