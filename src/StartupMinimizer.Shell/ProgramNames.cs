using System.Runtime.InteropServices;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>The names programs are shown with, where the one of the entry is not for people.</summary>
internal static partial class ProgramNames
{
    public static string Of(StartupEntry entry) => entry.Source switch
    {
        StartupSource.PackagedApp => OfPackagedApp(entry.Target.AppUserModelId) ?? entry.Name,
        StartupSource.ScheduledTask => entry.Name[(entry.Name.LastIndexOf('\\') + 1)..],
        _ => entry.Name,
    };

    /// <summary>The name of a program the user pointed at.</summary>
    public static string Of(ProgramIdentity identity, string? path, string title) => identity switch
    {
        ProgramIdentity.Packaged { App: { } app } packaged => OfPackagedApp($"{packaged.Family}!{app}") ?? title,
        ProgramIdentity.WebApp when title.Length > 0 => title,
        _ => Path.GetFileNameWithoutExtension(path) ?? title,
    };

    /// <summary>The name the Start menu gives it.</summary>
    private static string? OfPackagedApp(string? appId)
    {
        var itemId = typeof(IShellItem).GUID;

        if (SHCreateItemFromParsingName($@"shell:AppsFolder\{appId}", 0, ref itemId, out var item) != 0)
        {
            return null;
        }

        try
        {
            if (item.GetDisplayName(0, out var name) != 0)
            {
                return null;
            }

            var text = Marshal.PtrToStringUni(name);
            Marshal.FreeCoTaskMem(name);

            return text;
        }
        finally
        {
            _ = Marshal.ReleaseComObject(item);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string name, nint context, ref Guid interfaceId, out IShellItem item);

    /// <remarks>The order of the methods is their place in the table of the interface.</remarks>
    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        [PreserveSig]
        int BindToHandler(nint context, ref Guid handler, ref Guid interfaceId, out nint result);

        [PreserveSig]
        int GetParent(out nint parent);

        [PreserveSig]
        int GetDisplayName(uint kind, out nint name);
    }
}
