using Microsoft.Win32;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>The programs written in the <c>Run</c> keys of the registry.</summary>
internal static class RunKeys
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string PolicyRun = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public static List<StartupEntry> Read()
    {
        var entries = new List<StartupEntry>();

        Read(RegistryHive.CurrentUser, RegistryView.Registry64, Run, "Run", StartupSource.UserRunKey, entries);
        Read(RegistryHive.LocalMachine, RegistryView.Registry64, Run, "Run", StartupSource.MachineRunKey, entries);
        Read(RegistryHive.LocalMachine, RegistryView.Registry32, Run, "Run32", StartupSource.MachineRunKey32, entries);
        Read(RegistryHive.CurrentUser, RegistryView.Registry64, PolicyRun, null, StartupSource.PolicyRunKey, entries);
        Read(RegistryHive.LocalMachine, RegistryView.Registry64, PolicyRun, null, StartupSource.PolicyRunKey, entries);

        return entries;
    }

    /// <summary>What the user decided in Task Manager about an entry of the given kind.</summary>
    public static bool IsApproved(RegistryHive hive, string kind, string name)
    {
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var approved = root.OpenSubKey(Approved + kind);

        return StartupApproval.IsEnabled(approved?.GetValue(name) as byte[]);
    }

    private static void Read(
        RegistryHive hive,
        RegistryView view,
        string path,
        string? approvalKind,
        StartupSource source,
        List<StartupEntry> entries)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using var run = root.OpenSubKey(path);

        foreach (var name in run?.GetValueNames() ?? [])
        {
            if (run!.GetValue(name) is not string { Length: > 0 } command)
            {
                continue;
            }

            var target = CommandLine.Parse(Environment.ExpandEnvironmentVariables(command), File.Exists);

            entries.Add(new StartupEntry(
                source,
                name,
                target,
                StartupInventory.IdentityOf(target),
                IsEnabled: approvalKind is null || IsApproved(hive, approvalKind, name)));
        }
    }
}
