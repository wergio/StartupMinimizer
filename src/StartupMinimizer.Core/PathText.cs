using System.Text.RegularExpressions;

namespace StartupMinimizer.Core;

/// <summary>
/// Paths as text: nothing here looks at the disk, so that what the core decides does not
/// depend on what is installed.
/// </summary>
public static partial class PathText
{
    /// <summary>What stands for a version number in a path pattern: no file name can hold it.</summary>
    public const string AnyVersion = "*";

    /// <summary>The path without the spaces and quotes that may surround it.</summary>
    public static string Trimmed(string? path) => path?.Trim().Trim('"').Trim() ?? string.Empty;

    /// <summary>
    /// One writing for one file: Windows separators, no redundant segments, no trailing
    /// separator. Text that is not a fully qualified path is only trimmed.
    /// </summary>
    public static string Canonical(string? path)
    {
        var text = Trimmed(path);
        var windows = text.Replace('/', '\\');

        if (!Path.IsPathFullyQualified(windows))
        {
            return text;
        }

        var root = Path.GetPathRoot(windows) ?? string.Empty;
        var segments = new List<string>();

        foreach (var segment in windows[root.Length..].Split('\\'))
        {
            switch (segment)
            {
                case "" or ".":
                    break;
                case "..":
                    // Never past the root: "C:\..\x" is "C:\x", the way Windows reads it.
                    if (segments.Count > 0)
                    {
                        segments.RemoveAt(segments.Count - 1);
                    }

                    break;
                default:
                    segments.Add(segment);
                    break;
            }
        }

        return segments.Count == 0 ? root : root.TrimEnd('\\') + '\\' + string.Join('\\', segments);
    }

    /// <summary>
    /// The canonical path with the version numbers of its folders replaced by
    /// <see cref="AnyVersion" />: <c>…\Drive\135.0.1.0\drive.exe</c> and
    /// <c>…\Drive\136.0.0.0\drive.exe</c> are the same program, updated.
    /// </summary>
    /// <remarks>
    /// Only numbers with at least one dot count as a version, so that <c>Office16</c> and
    /// <c>Office15</c> stay two programs. The file name is never touched.
    /// </remarks>
    public static string WithoutVersions(string? path)
    {
        var canonical = Canonical(path);
        var name = canonical.LastIndexOf('\\');

        return name < 0
            ? canonical
            : VersionNumber().Replace(canonical[..name], AnyVersion) + canonical[name..];
    }

    [GeneratedRegex(@"\d+(\.\d+)+")]
    private static partial Regex VersionNumber();
}
