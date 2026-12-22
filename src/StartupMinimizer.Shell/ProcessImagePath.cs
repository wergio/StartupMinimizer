using System.Runtime.InteropServices;

namespace StartupMinimizer.Shell;

/// <summary>
/// The executable of a running process. It is what a rule is written with and what a window is
/// traced back to, so both the Win32 adapter and the list of running programs ask it here
/// rather than each opening processes their own way.
/// </summary>
internal static partial class ProcessImagePath
{
    /// <summary>
    /// The room given to a path read from a process. Windows can hold longer ones, but a path
    /// that does not fit is a path a rule could never have been written for by hand, and the
    /// buffer is allocated once per process of every pass.
    /// </summary>
    private const int MaximumPathLength = 1024;

    /// <summary>
    /// The lightest right the query needs. Asked for anything more, the call would fail on the
    /// processes of another user and on the elevated ones, which are exactly the ones the
    /// diagnostic log has to be able to name.
    /// </summary>
    private const uint ProcessQueryLimitedInformation = 0x1000;

    /// <summary>
    /// The full path of the executable, or <see langword="null" /> when it cannot be read. A
    /// process that refuses to be opened is the ordinary reason, and not an error: the
    /// processes of the operating system itself are the usual case.
    /// </summary>
    public static string? Of(uint processId)
    {
        if (processId == 0)
        {
            return null;
        }

        var process = OpenProcess(ProcessQueryLimitedInformation, inheritHandle: false, processId);

        if (process == 0)
        {
            return null;
        }

        try
        {
            var path = new char[MaximumPathLength];
            var length = (uint)path.Length;

            return QueryFullProcessImageName(process, flags: 0, path, ref length)
                ? new string(path, 0, (int)length)
                : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    /// <remarks>Returns zero when the process refuses to be opened.</remarks>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    /// <remarks>
    /// The length goes in as the room available and comes back as the number of characters
    /// written, without the terminator.
    /// </remarks>
    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "QueryFullProcessImageNameW",
        StringMarshalling = StringMarshalling.Utf16,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageName(
        nint process,
        uint flags,
        [Out] char[] path,
        ref uint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
