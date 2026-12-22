using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>What a Windows shortcut launches.</summary>
internal static partial class Shortcut
{
    private const int MaximumLength = 2048;

    /// <summary>The name of an item inside its own folder. <c>SIGDN_PARENTRELATIVEPARSING</c>.</summary>
    private const uint NameInItsFolder = 0x80018001;

    /// <remarks>
    /// The shell is not asked to go looking for a target that has moved: that can take seconds
    /// and put a window on screen.
    /// </remarks>
    public static LaunchTarget TargetOf(string shortcutPath)
    {
        object? link = null;

        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(shortcutPath, dwMode: 0);

            var shellLink = (IShellLinkW)link;
            var path = new StringBuilder(MaximumLength);
            var arguments = new StringBuilder(MaximumLength);

            shellLink.GetPath(path, path.Capacity, findData: 0, flags: 0);
            shellLink.GetArguments(arguments, arguments.Capacity);

            // The shortcut of a packaged application holds no path at all, but an item of the
            // Applications folder, whose name there is the identifier of the application.
            return path.Length > 0
                ? new LaunchTarget(Environment.ExpandEnvironmentVariables(path.ToString()), arguments.ToString())
                : new LaunchTarget(Executable: null, arguments.ToString(), ItemName(shellLink));
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            // The entry is still there, and is listed as one that is not understood.
            return new LaunchTarget(Executable: null);
        }
        finally
        {
            if (link is not null)
            {
                _ = Marshal.FinalReleaseComObject(link);
            }
        }
    }

    private static string? ItemName(IShellLinkW link)
    {
        link.GetIDList(out var item);

        if (item == 0)
        {
            return null;
        }

        try
        {
            if (SHGetNameFromIDList(item, NameInItsFolder, out var name) != 0)
            {
                return null;
            }

            var text = Marshal.PtrToStringUni(name);
            Marshal.FreeCoTaskMem(name);

            return text;
        }
        finally
        {
            Marshal.FreeCoTaskMem(item);
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHGetNameFromIDList(nint item, uint kind, out nint name);

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private sealed class ShellLink
    {
    }

    /// <remarks>
    /// The order of the methods is their place in the table of the interface: the ones in
    /// between are declared because they have to be counted, and the ones after are left out.
    /// </remarks>
    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, nint findData, uint flags);

        void GetIDList(out nint item);

        void SetIDList(nint item);

        void GetDescription([Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);

        void GetWorkingDirectory([Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);

        void GetArguments([Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
    }
}
