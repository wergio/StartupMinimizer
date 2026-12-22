using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// The startup tasks declared by packaged (Microsoft Store) applications: the switches Windows
/// shows under Settings, Apps, Startup.
/// </summary>
internal static partial class PackagedStartupTasks
{
    /// <summary>Where Windows keeps the state of each task, by package family.</summary>
    private const string StatesPath =
        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

    private const int Enabled = 2;
    private const int EnabledByPolicy = 4;

    private const int InsufficientBuffer = 122;

    public static List<StartupEntry> Read()
    {
        var entries = new List<StartupEntry>();

        using var states = Registry.CurrentUser.OpenSubKey(StatesPath);

        foreach (var family in states?.GetSubKeyNames() ?? [])
        {
            using var package = states!.OpenSubKey(family);

            foreach (var taskId in package?.GetSubKeyNames() ?? [])
            {
                using var task = package!.OpenSubKey(taskId);

                // Other settings of the package live beside the tasks and have no state.
                if (task?.GetValue("State") is not int state || Declaration(family, taskId) is not { } appId)
                {
                    continue;
                }

                var target = new LaunchTarget(Executable: null, AppUserModelId: $"{family}!{appId}");

                entries.Add(new StartupEntry(
                    StartupSource.PackagedApp,
                    family.Split('_')[0],
                    target,
                    ProgramIdentity.Of(target),
                    IsEnabled: state is Enabled or EnabledByPolicy));
            }
        }

        return entries;
    }

    /// <summary>
    /// The application of the package that declares the task, or <see langword="null" /> when
    /// the package is no longer installed or no longer declares it.
    /// </summary>
    private static string? Declaration(string family, string taskId)
    {
        foreach (var folder in InstallFolders(family))
        {
            try
            {
                var manifest = XElement.Load(Path.Combine(folder, "AppxManifest.xml"));

                foreach (var application in manifest.Descendants().Where(element => element.Name.LocalName == "Application"))
                {
                    if (application.Descendants().Any(element => element.Name.LocalName == "StartupTask"
                        && taskId.Equals(element.Attribute("TaskId")?.Value, StringComparison.OrdinalIgnoreCase)))
                    {
                        return application.Attribute("Id")?.Value;
                    }
                }
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException or XmlException)
            {
                // One package that cannot be read is one entry missing, not a list missing.
            }
        }

        return null;
    }

    private static List<string> InstallFolders(string family)
    {
        uint count = 0;
        uint length = 0;

        if (GetPackagesByPackageFamily(family, ref count, null, ref length, null) != InsufficientBuffer)
        {
            return [];
        }

        var names = new nint[count];
        var buffer = GC.AllocateArray<char>((int)length, pinned: true);
        var folders = new List<string>();

        if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0)
        {
            return [];
        }

        foreach (var name in names)
        {
            // The names point into the buffer, which is pinned and still referenced below.
            var fullName = Marshal.PtrToStringUni(name)!;
            var path = new char[1024];
            var pathLength = (uint)path.Length;

            if (GetPackagePathByFullName(fullName, ref pathLength, path) == 0)
            {
                folders.Add(new string(path, 0, (int)pathLength - 1));
            }
        }

        GC.KeepAlive(buffer);

        return folders;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetPackagesByPackageFamily(
        string family,
        ref uint count,
        [Out] nint[]? fullNames,
        ref uint bufferLength,
        [Out] char[]? buffer);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetPackagePathByFullName(string fullName, ref uint length, [Out] char[] path);
}
