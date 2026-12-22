namespace StartupMinimizer.Core;

/// <summary>Takes apart the command lines Startup entries are written as.</summary>
public static class CommandLine
{
    /// <summary>Tells the executable of a command line from its arguments.</summary>
    /// <param name="commandLine">The command, with its environment variables expanded.</param>
    /// <param name="fileExists">
    /// Whether a file is there. A path with spaces and without quotes is ambiguous as text, and
    /// Windows itself settles it by looking.
    /// </param>
    public static LaunchTarget Parse(string? commandLine, Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        var text = commandLine?.Trim() ?? string.Empty;

        if (text.Length == 0)
        {
            return new LaunchTarget(Executable: null);
        }

        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);

            return end < 0
                ? new LaunchTarget(text[1..].Trim())
                : new LaunchTarget(text[1..end].Trim(), text[(end + 1)..].Trim());
        }

        // The shortest beginning that is a file wins, which is the order Windows tries them in.
        for (var end = NextSpace(text, 0); ; end = NextSpace(text, end + 1))
        {
            var candidate = text[..end];

            if (fileExists(candidate))
            {
                return new LaunchTarget(candidate, text[end..].Trim());
            }

            if (fileExists(candidate + ".exe"))
            {
                return new LaunchTarget(candidate + ".exe", text[end..].Trim());
            }

            if (end == text.Length)
            {
                break;
            }
        }

        // The program is gone: the extension is then the best sign of where its path ended.
        var extension = text.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase);
        var length = extension >= 0 ? extension + 4
            : text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? text.Length
            : NextSpace(text, 0);

        return new LaunchTarget(text[..length], text[length..].Trim());
    }

    /// <summary>The arguments one by one, without the quotes that held them together.</summary>
    public static IReadOnlyList<string> Split(string? arguments)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        var started = false;

        foreach (var character in arguments ?? string.Empty)
        {
            if (character == '"')
            {
                quoted = !quoted;
                started = true;
            }
            else if (char.IsWhiteSpace(character) && !quoted)
            {
                if (started)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    started = false;
                }
            }
            else
            {
                current.Append(character);
                started = true;
            }
        }

        if (started)
        {
            result.Add(current.ToString());
        }

        return result;
    }

    /// <summary>
    /// The value of an option written as <c>--name=value</c> or <c>--name value</c>, or
    /// <see langword="null" /> when it is not there.
    /// </summary>
    public static string? OptionValue(string? arguments, string option)
    {
        var parts = Split(arguments);

        for (var index = 0; index < parts.Count; index++)
        {
            if (parts[index].StartsWith(option + "=", StringComparison.OrdinalIgnoreCase))
            {
                return parts[index][(option.Length + 1)..];
            }

            if (parts[index].Equals(option, StringComparison.OrdinalIgnoreCase) && index + 1 < parts.Count)
            {
                return parts[index + 1];
            }
        }

        return null;
    }

    /// <summary>
    /// The scheduled task a shortcut runs through <c>schtasks /run /tn</c>, which is the usual
    /// way of starting a program as administrator without being asked; otherwise
    /// <see langword="null" />.
    /// </summary>
    public static string? ScheduledTaskRunBy(LaunchTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        var isSchtasks = Path.GetFileNameWithoutExtension(PathText.Trimmed(target.Executable))
            .Equals("schtasks", StringComparison.OrdinalIgnoreCase);

        return isSchtasks && Split(target.Arguments).Contains("/run", StringComparer.OrdinalIgnoreCase)
            ? OptionValue(target.Arguments, "/tn")
            : null;
    }

    /// <summary>
    /// What a <c>cmd /c</c> really launches, when it is there only to launch one program,
    /// with <c>start</c> or without; any other target is returned as it is.
    /// </summary>
    public static LaunchTarget Unwrapped(LaunchTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!Path.GetFileNameWithoutExtension(PathText.Trimmed(target.Executable))
            .Equals("cmd", StringComparison.OrdinalIgnoreCase))
        {
            return target;
        }

        var parts = Split(target.Arguments);
        var index = 0;

        while (index < parts.Count && !parts[index].Equals("/c", StringComparison.OrdinalIgnoreCase))
        {
            index++;
        }

        index++;

        if (index < parts.Count && parts[index].Equals("start", StringComparison.OrdinalIgnoreCase))
        {
            // Between start and the program there can be a title and some options. Without
            // start, the program is the very next thing or this is a command of another kind.
            index++;

            while (index < parts.Count && !IsProgram(parts[index]))
            {
                index++;
            }
        }

        return index < parts.Count && IsProgram(parts[index])
            ? new LaunchTarget(
                parts[index],
                string.Join(' ', parts.Skip(index + 1).Select(part => part.Contains(' ') ? $"\"{part}\"" : part)))
            : target;

        static bool IsProgram(string part) =>
            part.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(part);
    }

    private static int NextSpace(string text, int from)
    {
        var space = from >= text.Length ? -1 : text.IndexOf(' ', from);

        return space < 0 ? text.Length : space;
    }
}
