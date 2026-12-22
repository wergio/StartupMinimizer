using System.Runtime.InteropServices;

namespace StartupMinimizer.Shell;

/// <summary>
/// Expands a path written in short (8.3) form into the long form the user reads in the list.
/// It is the one step of path comparison that cannot be done by looking at the text, so the
/// core asks for it as a function and the answer comes from here.
/// </summary>
internal static partial class ShortPathResolver
{
    /// <remarks>
    /// A first guess at the buffer, generous enough that the common path needs a single call.
    /// </remarks>
    private const int InitialBufferLength = 512;

    /// <summary>
    /// The long form of <paramref name="path"/>, or <paramref name="path"/> itself when there
    /// is nothing to expand — which includes the executable no longer being where the rule
    /// says it is. A rule that points nowhere keeps the path the user wrote: work item 04
    /// flags it in the list, it is not this function's place to alter it.
    /// </summary>
    public static string ToLongForm(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var buffer = new char[InitialBufferLength];
        var length = GetLongPathName(path, buffer, (uint)buffer.Length);

        if (length > buffer.Length)
        {
            buffer = new char[length];
            length = GetLongPathName(path, buffer, (uint)buffer.Length);
        }

        return length == 0 || length > buffer.Length ? path : new string(buffer, 0, (int)length);
    }

    /// <remarks>
    /// Returns the number of characters written, without the terminator; the size the buffer
    /// should have had, terminator included, when it was too small; zero on failure, which is
    /// what a path that does not exist produces.
    /// </remarks>
    [LibraryImport("kernel32.dll", EntryPoint = "GetLongPathNameW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetLongPathName(string shortPath, [Out] char[] longPath, uint bufferLength);
}
