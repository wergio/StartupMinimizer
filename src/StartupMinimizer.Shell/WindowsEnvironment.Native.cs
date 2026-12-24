using System.Runtime.InteropServices;

namespace StartupMinimizer.Shell;

/// <summary>The Windows declarations the adapter is built on.</summary>
internal sealed partial class WindowsEnvironment
{
    private const uint GetWindowOwner = 4;
    private const int ShowWindowMinimize = 6;
    private const int ShowWindowMinimizedNoActivate = 7;
    private const uint PlacementRestoresMaximized = 0x0002;
    private const int Style = -16;
    private const nint StyleMaximizeBox = 0x00010000;
    private const int ExtendedStyle = -20;
    private const nint ExtendedStyleAppWindow = 0x00040000;
    private const nint ExtendedStyleToolWindow = 0x00000080;
    private const uint AncestorRoot = 2;

    /// <summary>Both coordinates of where Windows keeps minimized windows.</summary>
    private const int MinimizedPlace = -32000;

    // SWP_NOSIZE, SWP_NOZORDER, SWP_NOACTIVATE and SWP_NOSENDCHANGING.
    private const uint OnlyMoveWithoutAsking = 0x0001 | 0x0004 | 0x0010 | 0x0400;
    private const int MinimumWindowHeight = 29;
    private const int MinimizedWindowHeight = 58;
    private const uint EventObjectShown = 0x8002;
    private const uint OutOfContext = 0x0000;
    private const uint SkipOwnProcess = 0x0002;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const ushort VariantUnicodeString = 31;
    private const uint CurrentSession = 0xFFFFFFFF;
    private const int SessionInformationClass = 24;

    // WTSINFOW, read by offset: eight counters, three names (32, 17 and 21 characters), four
    // bytes of padding, three times, and then the logon time and the current one.
    private const int LogonTimeOffset = (8 * sizeof(uint)) + ((32 + 17 + 21) * sizeof(char)) + 4 + (3 * sizeof(long));
    private const int SessionInformationLength = LogonTimeOffset + (2 * sizeof(long));

    private static readonly PropertyKey AppUserModelIdKey = new()
    {
        Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
        Id = 5,
    };

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowCallback(nint window, nint state);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void WinEventCallback(
        nint hook,
        uint eventId,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(WindowCallback callback, nint state);

    [LibraryImport("user32.dll")]
    private static partial nint SetWinEventHook(
        uint firstEvent,
        uint lastEvent,
        nint module,
        WinEventCallback callback,
        uint processId,
        uint threadId,
        uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWinEvent(nint hook);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint relation);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(nint window, ref Placement placement);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPlacement(nint window, ref Placement placement);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rectangle rectangle);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint window, uint relation);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetWindowText(nint window, [Out] char[] text, int length);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("kernel32.dll", EntryPoint = "K32EnumProcesses")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumProcesses([Out] uint[] ids, uint size, out uint written);

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetApplicationUserModelId(nint process, ref uint length, [Out] char[] text);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WTSQuerySessionInformation(
        nint server,
        uint session,
        int informationClass,
        out nint information,
        out uint length);

    [LibraryImport("wtsapi32.dll")]
    private static partial void WTSFreeMemory(nint information);

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(nint window, ref Guid interfaceId, out IPropertyStore store);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInput input);

    /// <summary>WINDOWPLACEMENT, with its points and its rectangle spelled out.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public uint Size;
        public uint Flags;
        public uint ShowCommand;
        public int MinimizedX;
        public int MinimizedY;
        public int MaximizedX;
        public int MaximizedY;
        public int NormalLeft;
        public int NormalTop;
        public int NormalRight;
        public int NormalBottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput
    {
        public uint Size;
        public uint Time;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyValue
    {
        public ushort Kind;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public nint Pointer;
        public nint Second;
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out uint count);

        [PreserveSig]
        int GetAt(uint index, out PropertyKey key);

        [PreserveSig]
        int GetValue(ref PropertyKey key, out PropertyValue value);
    }
}
