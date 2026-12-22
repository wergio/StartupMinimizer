namespace StartupMinimizer.Core;

/// <summary>
/// Reads the record Windows keeps, apart from the entry itself, when the user turns a startup
/// program off from Task Manager.
/// </summary>
public static class StartupApproval
{
    /// <remarks>
    /// The lowest bit of the first byte is the one that says «off». An entry with no record is
    /// an entry nobody ever touched, and it starts.
    /// </remarks>
    public static bool IsEnabled(byte[]? record) => record is not { Length: > 0 } || (record[0] & 1) == 0;
}
