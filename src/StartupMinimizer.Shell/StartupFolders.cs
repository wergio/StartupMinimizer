using Microsoft.Win32;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>The programs and shortcuts in the two Startup folders.</summary>
internal static class StartupFolders
{
    public static List<StartupEntry> Read(ScheduledTasks tasks)
    {
        var entries = new List<StartupEntry>();

        Read(Environment.SpecialFolder.Startup, RegistryHive.CurrentUser, StartupSource.UserStartupFolder, tasks, entries);
        Read(Environment.SpecialFolder.CommonStartup, RegistryHive.LocalMachine, StartupSource.CommonStartupFolder, tasks, entries);

        return entries;
    }

    private static void Read(
        Environment.SpecialFolder folder,
        RegistryHive approvalHive,
        StartupSource source,
        ScheduledTasks tasks,
        List<StartupEntry> entries)
    {
        var path = Environment.GetFolderPath(folder);

        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in new DirectoryInfo(path).EnumerateFiles())
        {
            // desktop.ini, which every one of these folders has.
            if (file.Attributes.HasFlag(FileAttributes.Hidden))
            {
                continue;
            }

            var isShortcut = file.Extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase);
            var isProgram = file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase);
            var target = isShortcut ? Shortcut.TargetOf(file.FullName) : new LaunchTarget(file.FullName);

            // A shortcut that runs a task stands for the program of the task, not for schtasks.
            var task = CommandLine.ScheduledTaskRunBy(target) is { } name ? tasks.Find(name) : null;

            if (task is { Launches: [var launched, ..] })
            {
                target = launched;
            }

            entries.Add(new StartupEntry(
                source,
                Path.GetFileNameWithoutExtension(file.Name),
                target,
                // A script or a document is opened by some other program, which is not known here.
                Identity: isShortcut || isProgram ? StartupInventory.IdentityOf(target) : null,
                IsEnabled: RunKeys.IsApproved(approvalHive, "StartupFolder", file.Name),
                RunsElevated: task?.RunsElevated ?? false));
        }
    }
}
