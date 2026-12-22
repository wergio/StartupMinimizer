using System.Runtime.InteropServices;

namespace StartupMinimizer.Shell;

/// <summary>
/// The Windows declarations the single instance guard is built on, kept apart from what it
/// does with them so that reading the guard does not mean reading the calling conventions
/// first.
/// </summary>
internal sealed partial class SingleInstance
{
    /// <summary>Every top-level window in the session. <c>HWND_BROADCAST</c>.</summary>
    private const nint AllTopLevelWindows = 0xFFFF;

    /// <summary>
    /// Whichever process turns out to want it, this one not knowing which. <c>ASFW_ANY</c>.
    /// </summary>
    private const uint AnyProcess = 0xFFFFFFFF;

    /// <summary>
    /// A window that stays out of the taskbar and out of the task switcher.
    /// <c>WS_EX_TOOLWINDOW</c>.
    /// </summary>
    private const int ToolWindow = 0x00000080;

    /// <summary>
    /// The number this name has in every process of the session. Asked twice for the same
    /// name it answers the same number, which is the whole mechanism.
    /// </summary>
    /// <remarks>Zero when the name could not be registered.</remarks>
    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string name);

    /// <remarks>
    /// It puts the message in the queue of the thread that owns the window and returns at
    /// once, without waiting for anything to be made of it.
    /// </remarks>
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wordParameter, nint longParameter);

    /// <summary>
    /// Hands another process the right to put a window in front, which Windows otherwise
    /// grants only to the process the user is already working in.
    /// </summary>
    /// <remarks>
    /// It fails when the caller has no such right to give, and the failure is not worth
    /// reading: what follows it is the same message either way.
    /// </remarks>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint processId);
}
