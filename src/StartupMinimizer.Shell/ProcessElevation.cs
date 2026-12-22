using System.Runtime.InteropServices;

namespace StartupMinimizer.Shell;

/// <summary>
/// Whether a running process runs as administrator. It is the one question that turns a
/// minimize command which changed nothing into a limit of the system the user can be told
/// about, instead of a defect they will go looking for.
/// </summary>
/// <remarks>
/// It is asked of the processes this application commanded a window of, and of no others: it
/// opens the process and its token, which is more than the windows of a whole logon are worth
/// putting through.
/// <para>
/// The process is opened here and not through <see cref="ProcessImagePath" />, although both
/// go through the same door. What that type owns is the one reading a rule is matched against,
/// taken of every window of a whole logon; this is a different question, asked of the handful
/// of windows this application commanded and only once the command has failed. Folding them
/// would make one type read a process for two unrelated reasons, and would put the cost of
/// this question on every window of the logon. The price is the two declarations repeated
/// below, and it is the cheaper side of the trade.
/// </para>
/// </remarks>
internal static partial class ProcessElevation
{
    /// <summary>
    /// The lightest right that can open a process of another integrity level, and the one the
    /// executable path is read with. <c>PROCESS_QUERY_LIMITED_INFORMATION</c>.
    /// </summary>
    private const uint ProcessQueryLimitedInformation = 0x1000;

    /// <summary>
    /// The right the documentation of <c>OpenProcessToken</c> asks for.
    /// <c>PROCESS_QUERY_INFORMATION</c>.
    /// </summary>
    private const uint ProcessQueryInformation = 0x0400;

    /// <summary>Reading the token is all that is wanted of it. <c>TOKEN_QUERY</c>.</summary>
    private const uint TokenQuery = 0x0008;

    /// <summary>
    /// Whether the token belongs to a process running elevated. <c>TokenElevation</c>, whose
    /// information is one <c>BOOL</c> — the <c>TOKEN_ELEVATION</c> structure is that and
    /// nothing else, so it is read as the four bytes it is.
    /// </summary>
    private const int TokenElevationClass = 20;

    private const uint TokenElevationLength = sizeof(int);

    /// <summary>
    /// Whether the process runs as administrator. A process that will not answer — one of
    /// another user, one of the operating system, one that has ended in the meantime — is
    /// reported as an ordinary one: what a yes is used for is to name a known limit, and
    /// naming it on a reading that failed would be worse than not naming it at all.
    /// </summary>
    public static bool Of(uint processId)
    {
        if (processId == 0)
        {
            return false;
        }

        // Two ways in, because which of them Windows grants over a process running as
        // administrator is exactly what cannot be decided from here: the lighter right is what
        // opens such a process at all, and the heavier one is what the documentation of
        // OpenProcessToken asks for. Whichever answers first is the answer.
        return ReadThroughToken(processId, ProcessQueryLimitedInformation)
            ?? ReadThroughToken(processId, ProcessQueryInformation)
            ?? false;
    }

    /// <summary>
    /// Opens the process with that right and reads the elevation off its token.
    /// </summary>
    /// <returns>
    /// What the token says, or <see langword="null" /> when the process or its token could not
    /// be opened this way — which is a question left unanswered and not a no.
    /// </returns>
    private static bool? ReadThroughToken(uint processId, uint access)
    {
        var process = OpenProcess(access, inheritHandle: false, processId);

        if (process == 0)
        {
            return null;
        }

        try
        {
            if (!OpenProcessToken(process, TokenQuery, out var token))
            {
                return null;
            }

            try
            {
                return GetTokenInformation(
                    token,
                    TokenElevationClass,
                    out var isElevated,
                    TokenElevationLength,
                    out _)
                    ? isElevated != 0
                    : null;
            }
            finally
            {
                _ = CloseHandle(token);
            }
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    /// <remarks>Returns zero when the process refuses to be opened with that right.</remarks>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint desiredAccess, out nint token);

    /// <remarks>
    /// The information is handed back into the four bytes of a <c>TOKEN_ELEVATION</c>, and the
    /// length written there is of no use to a caller that asked for a fixed-size class.
    /// </remarks>
    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(
        nint token,
        int informationClass,
        out int information,
        uint informationLength,
        out uint returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
