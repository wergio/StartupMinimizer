using System.Xml;
using System.Xml.Linq;

namespace StartupMinimizer.Core;

/// <summary>What a scheduled task does, read from the XML Windows describes it with.</summary>
/// <param name="StartsAtLogon">Whether the logon of the user in question triggers it.</param>
/// <param name="RunsElevated">Whether it runs as administrator.</param>
/// <param name="Launches">The programs it launches, with their environment variables as written.</param>
public sealed record ScheduledTaskDefinition(
    bool StartsAtLogon,
    bool RunsElevated,
    IReadOnlyList<LaunchTarget> Launches)
{
    /// <summary>The accounts of the system itself, whose programs have no window on the desktop.</summary>
    private static readonly HashSet<string> ServiceAccounts = new(StringComparer.OrdinalIgnoreCase)
    {
        "S-1-5-18", "S-1-5-19", "S-1-5-20", "SYSTEM", @"NT AUTHORITY\SYSTEM",
        @"NT AUTHORITY\LOCAL SERVICE", @"NT AUTHORITY\NETWORK SERVICE",
    };

    /// <param name="xml">The definition, as Task Scheduler exports it.</param>
    /// <param name="isCurrentUser">
    /// Whether an account, written as a name or as a SID, is the one logging on.
    /// </param>
    /// <returns><see langword="null" /> when the text is not a task definition.</returns>
    public static ScheduledTaskDefinition? Parse(string xml, Func<string, bool> isCurrentUser)
    {
        ArgumentNullException.ThrowIfNull(isCurrentUser);

        XElement task;

        try
        {
            task = XElement.Parse(xml);
        }
        catch (XmlException)
        {
            return null;
        }

        var principal = Child(Child(task, "Principals"), "Principal");
        var account = Text(principal, "UserId");
        var isForThisUser = account is null || (!ServiceAccounts.Contains(account) && isCurrentUser(account));

        var startsAtLogon = isForThisUser && Children(Child(task, "Triggers"), "LogonTrigger").Any(trigger =>
            !"false".Equals(Text(trigger, "Enabled"), StringComparison.OrdinalIgnoreCase)
            && (Text(trigger, "UserId") is not { } user || isCurrentUser(user)));

        return new ScheduledTaskDefinition(
            startsAtLogon,
            RunsElevated: Text(principal, "RunLevel") == "HighestAvailable",
            [.. Children(Child(task, "Actions"), "Exec")
                .Select(action => new LaunchTarget(Text(action, "Command"), Text(action, "Arguments") ?? string.Empty))]);
    }

    // By local name: the namespace is the same in every version of the format, and nothing here
    // would be decided differently if it were not.
    private static IEnumerable<XElement> Children(XElement? parent, string name) =>
        parent?.Elements().Where(element => element.Name.LocalName == name) ?? [];

    private static XElement? Child(XElement? parent, string name) => Children(parent, name).FirstOrDefault();

    private static string? Text(XElement? parent, string name) =>
        Child(parent, name)?.Value.Trim() is { Length: > 0 } text ? text : null;
}
