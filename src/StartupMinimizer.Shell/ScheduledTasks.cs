using System.Runtime.InteropServices;
using System.Security.Principal;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>The scheduled tasks of this machine, as far as this user is allowed to see them.</summary>
internal sealed class ScheduledTasks : IDisposable
{
    /// <summary>The tasks of Windows itself, hundreds of them, none of which is a program of the user.</summary>
    private const string WindowsFolder = @"\Microsoft\Windows";

    /// <summary><c>TASK_CREATE_OR_UPDATE</c>.</summary>
    private const int CreateOrUpdate = 6;

    /// <summary><c>TASK_LOGON_INTERACTIVE_TOKEN</c>: only while the user is logged on.</summary>
    private const int InteractiveToken = 3;

    private readonly Lazy<ITaskService> service = new(Connect);

    public List<StartupEntry> StartedAtLogon()
    {
        var entries = new List<StartupEntry>();

        Read(service.Value.GetFolder(@"\"), entries);

        return entries;
    }

    /// <summary>What a task does, or <see langword="null" /> when there is no such task.</summary>
    public ScheduledTaskDefinition? Find(string name)
    {
        try
        {
            return DefinitionOf(service.Value.GetFolder(@"\").GetTask(name.TrimStart('\\')));
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            return null;
        }
    }

    /// <summary>
    /// Whether this application starts at logon from another place, as after its file is moved.
    /// A task the user disabled is left as it is.
    /// </summary>
    public bool ThisApplicationHasMoved()
    {
        try
        {
            var task = service.Value.GetFolder(@"\").GetTask(AutostartTask.Name);

            return task.Enabled
                && DefinitionOf(task) is { } definition
                && AutostartTask.PointsElsewhere(definition, Environment.ProcessPath!);
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            return false;
        }
    }

    /// <summary>Makes this application start at logon, from where it is now, or stop doing so.</summary>
    /// <returns>Why it could not be done, or <see langword="null" /> when it was.</returns>
    public string? StartThisApplicationAtLogon(bool starts)
    {
        try
        {
            var root = service.Value.GetFolder(@"\");

            if (starts)
            {
                using var user = WindowsIdentity.GetCurrent();

                root.RegisterTask(
                    AutostartTask.Name,
                    AutostartTask.Definition(Environment.ProcessPath!, user.User!.Value),
                    CreateOrUpdate,
                    userId: null,
                    password: null,
                    InteractiveToken,
                    sddl: null);
            }
            else if (Find(AutostartTask.Name) is not null)
            {
                root.DeleteTask(AutostartTask.Name, flags: 0);
            }

            return null;
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            return exception.Message;
        }
    }

    public void Dispose()
    {
        if (service.IsValueCreated)
        {
            _ = Marshal.FinalReleaseComObject(service.Value);
        }
    }

    private static ITaskService Connect()
    {
        var service = (ITaskService)(object)new TaskScheduler();

        service.Connect(Type.Missing, Type.Missing, Type.Missing, Type.Missing);

        return service;
    }

    private static void Read(ITaskFolder folder, List<StartupEntry> entries)
    {
        if (folder.Path.Equals(WindowsFolder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var tasks = folder.GetTasks(flags: 0);

        for (var index = 1; index <= tasks.Count; index++)
        {
            Read(tasks[index], entries);
        }

        var folders = folder.GetFolders(flags: 0);

        for (var index = 1; index <= folders.Count; index++)
        {
            Read(folders[index], entries);
        }
    }

    private static void Read(IRegisteredTask task, List<StartupEntry> entries)
    {
        // This application is not one of the programs it minimizes.
        if (task.Path == @"\" + AutostartTask.Name || DefinitionOf(task) is not { StartsAtLogon: true } definition)
        {
            return;
        }

        foreach (var target in definition.Launches)
        {
            entries.Add(new StartupEntry(
                StartupSource.ScheduledTask,
                task.Path,
                target,
                StartupInventory.IdentityOf(target),
                task.Enabled,
                definition.RunsElevated));
        }
    }

    private static ScheduledTaskDefinition? DefinitionOf(IRegisteredTask task)
    {
        var definition = ScheduledTaskDefinition.Parse(task.Xml, IsCurrentUser);

        return definition is null ? null : definition with
        {
            Launches = [.. definition.Launches.Select(target => target with
            {
                Executable = PathText.Trimmed(Environment.ExpandEnvironmentVariables(target.Executable ?? string.Empty)),
                Arguments = Environment.ExpandEnvironmentVariables(target.Arguments),
            })],
        };
    }

    private static bool IsCurrentUser(string account)
    {
        using var user = WindowsIdentity.GetCurrent();

        return account.Equals(user.User?.Value, StringComparison.OrdinalIgnoreCase)
            || account.Equals(user.Name, StringComparison.OrdinalIgnoreCase)
            || account.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase);
    }

    [ComImport]
    [Guid("0F87369F-A4E5-4CFC-BD3E-73E6154572DD")]
    private sealed class TaskScheduler
    {
    }

    // The interfaces of Task Scheduler, down to the last method used of each: the order of the
    // methods is their place in the table, so the ones in between have to be there.
    [ComImport]
    [Guid("2FABA4C7-4DA9-4013-9697-20CC3FD40F85")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface ITaskService
    {
        ITaskFolder GetFolder([MarshalAs(UnmanagedType.BStr)] string path);

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object GetRunningTasks(int flags);

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object NewTask(uint flags);

        void Connect(
            [MarshalAs(UnmanagedType.Struct)] object server,
            [MarshalAs(UnmanagedType.Struct)] object user,
            [MarshalAs(UnmanagedType.Struct)] object domain,
            [MarshalAs(UnmanagedType.Struct)] object password);
    }

    [ComImport]
    [Guid("8CFAC062-A080-4C15-9A88-AA7C2AF80DFC")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface ITaskFolder
    {
        string Name { [return: MarshalAs(UnmanagedType.BStr)] get; }

        string Path { [return: MarshalAs(UnmanagedType.BStr)] get; }

        ITaskFolder GetFolder([MarshalAs(UnmanagedType.BStr)] string path);

        ITaskFolderCollection GetFolders(int flags);

        ITaskFolder CreateFolder([MarshalAs(UnmanagedType.BStr)] string name, [MarshalAs(UnmanagedType.Struct)] object sddl);

        void DeleteFolder([MarshalAs(UnmanagedType.BStr)] string name, int flags);

        IRegisteredTask GetTask([MarshalAs(UnmanagedType.BStr)] string path);

        IRegisteredTaskCollection GetTasks(int flags);

        void DeleteTask([MarshalAs(UnmanagedType.BStr)] string name, int flags);

        IRegisteredTask RegisterTask(
            [MarshalAs(UnmanagedType.BStr)] string path,
            [MarshalAs(UnmanagedType.BStr)] string xml,
            int flags,
            [MarshalAs(UnmanagedType.Struct)] object? userId,
            [MarshalAs(UnmanagedType.Struct)] object? password,
            int logonType,
            [MarshalAs(UnmanagedType.Struct)] object? sddl);
    }

    [ComImport]
    [Guid("79184A66-8664-423F-97F1-637356A5D812")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface ITaskFolderCollection
    {
        int Count { get; }

        ITaskFolder this[[MarshalAs(UnmanagedType.Struct)] object index] { get; }
    }

    [ComImport]
    [Guid("86627EB4-42A7-41E4-A4D9-AC33A72F2D52")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IRegisteredTaskCollection
    {
        int Count { get; }

        IRegisteredTask this[[MarshalAs(UnmanagedType.Struct)] object index] { get; }
    }

    [ComImport]
    [Guid("9C86F320-DEE3-4DD1-B972-A303F26B061E")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IRegisteredTask
    {
        string Name { [return: MarshalAs(UnmanagedType.BStr)] get; }

        string Path { [return: MarshalAs(UnmanagedType.BStr)] get; }

        int State { get; }

        bool Enabled { [return: MarshalAs(UnmanagedType.VariantBool)] get; [param: MarshalAs(UnmanagedType.VariantBool)] set; }

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object Run([MarshalAs(UnmanagedType.Struct)] object parameters);

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object RunEx(
            [MarshalAs(UnmanagedType.Struct)] object parameters,
            int flags,
            int session,
            [MarshalAs(UnmanagedType.BStr)] string user);

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object GetInstances(int flags);

        double LastRunTime { get; }

        int LastTaskResult { get; }

        int NumberOfMissedRuns { get; }

        double NextRunTime { get; }

        object Definition { [return: MarshalAs(UnmanagedType.IUnknown)] get; }

        string Xml { [return: MarshalAs(UnmanagedType.BStr)] get; }
    }
}
