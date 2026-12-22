using System.Text.RegularExpressions;

namespace StartupMinimizer.Core;

/// <summary>
/// What makes a program the same program after an update has moved it. It is worked out from
/// what a Startup entry launches, and it is what windows are recognized by.
/// </summary>
/// <remarks>
/// A path alone is not enough in either direction: a Store application changes folder at every
/// update, and one <c>chrome.exe</c> is at once a browser and every web application installed
/// from it: a rule on the path would catch them all.
/// </remarks>
public abstract partial record ProgramIdentity
{
    /// <summary>
    /// Programs that run something else: a window of theirs says nothing about which entry
    /// opened it, and recognizing them would minimize every console the user opens.
    /// </summary>
    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "conhost.exe", "cscript.exe", "explorer.exe", "mshta.exe", "powershell.exe",
        "pwsh.exe", "rundll32.exe", "schtasks.exe", "wscript.exe", "wt.exe",
    };

    private ProgramIdentity()
    {
    }

    /// <summary>
    /// The identity written down: the same for the same program at every logon, to be compared
    /// without regard to case.
    /// </summary>
    public abstract string Key { get; }

    /// <summary>Whether the window belongs to this program.</summary>
    public abstract bool Matches(WindowIdentity window);

    /// <summary>
    /// The identity of what is launched, or <see langword="null" /> when it cannot be told.
    /// </summary>
    public static ProgramIdentity? Of(LaunchTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        target = CommandLine.Unwrapped(target);

        if (Packaged.FromAppId(target.AppUserModelId) is { } packaged)
        {
            return packaged;
        }

        if (WebApp.FromArguments(target.Arguments) is { } webApp)
        {
            return webApp;
        }

        var path = PathText.Canonical(target.Executable);

        if (!Path.IsPathFullyQualified(path) || Hosts.Contains(Path.GetFileName(path)))
        {
            return null;
        }

        return Packaged.FromPath(path) is { } fromPath ? fromPath : Desktop.FromLaunch(path, target.Arguments);
    }

    /// <summary>The identity a window gives its program, when the user points at the window.</summary>
    public static ProgramIdentity? OfWindow(WindowIdentity window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (Packaged.FromAppId(window.ProcessAppId) is { } packaged)
        {
            return packaged;
        }

        return WebApp.FromWindow(window) is { } webApp ? webApp : Of(new LaunchTarget(window.ProgramPath));
    }

    /// <summary>
    /// Reads back what <see cref="Key" /> wrote, or <see langword="null" /> when it is not that.
    /// </summary>
    public static ProgramIdentity? FromKey(string? key)
    {
        var separator = key?.IndexOf(':') ?? -1;

        if (separator < 0 || separator == key!.Length - 1)
        {
            return null;
        }

        var value = key[(separator + 1)..];

        return key[..separator] switch
        {
            "package" => Packaged.FromAppId(value) ?? new Packaged(value, App: null),
            "web" => new WebApp(value),
            "path" => new Desktop(value),
            _ => null,
        };
    }

    /// <summary>A packaged application, known by its family and not by its folder.</summary>
    /// <param name="Family">The package family name, which holds no version.</param>
    /// <param name="App">
    /// Which application of the package, or <see langword="null" /> when only the package is
    /// known and any of its applications will do.
    /// </param>
    public sealed partial record Packaged(string Family, string? App) : ProgramIdentity
    {
        public override string Key => App is null ? $"package:{Family}" : $"package:{Family}!{App}";

        public override bool Matches(WindowIdentity window)
        {
            ArgumentNullException.ThrowIfNull(window);

            var other = FromAppId(window.ProcessAppId) ?? FromPath(PathText.Canonical(window.ProgramPath));

            return other is not null
                && Family.Equals(other.Family, StringComparison.OrdinalIgnoreCase)
                && (App is null || other.App is null || App.Equals(other.App, StringComparison.OrdinalIgnoreCase));
        }

        internal static Packaged? FromAppId(string? appId)
        {
            var separator = appId?.IndexOf('!') ?? -1;

            return separator > 0 && separator < appId!.Length - 1
                ? new Packaged(appId[..separator], appId[(separator + 1)..])
                : null;
        }

        /// <summary>
        /// Reads the family from the folder of an installed package, or from the alias Windows
        /// keeps for it in the profile of the user.
        /// </summary>
        internal static Packaged? FromPath(string path)
        {
            var installed = InstalledPackage().Match(path);

            if (installed.Success)
            {
                return new Packaged($"{installed.Groups["name"].Value}_{installed.Groups["publisher"].Value}", App: null);
            }

            var alias = ExecutionAlias().Match(path);

            return alias.Success ? new Packaged(alias.Groups["family"].Value, App: null) : null;
        }

        // Name_Version_Architecture_ResourceId_Publisher, where the resource is usually empty.
        [GeneratedRegex(@"\\WindowsApps\\(?<name>[^\\_]+)_\d+(\.\d+)+_[^\\_]*_[^\\_]*_(?<publisher>[a-z0-9]{13})\\", RegexOptions.IgnoreCase)]
        private static partial Regex InstalledPackage();

        [GeneratedRegex(@"\\Microsoft\\WindowsApps\\(?<family>[^\\_]+_[a-z0-9]{13})\\", RegexOptions.IgnoreCase)]
        private static partial Regex ExecutionAlias();
    }

    /// <summary>A web application installed from a Chromium browser.</summary>
    /// <param name="Id">The identifier the browser gave it: 32 letters.</param>
    public sealed partial record WebApp(string Id) : ProgramIdentity
    {
        private const string Marker = "_crx_";

        /// <remarks>
        /// Fewer letters than this could belong to another application of the same browser.
        /// </remarks>
        private const int ShortestRecognizable = 12;

        public override string Key => $"web:{Id}";

        /// <remarks>
        /// The browser has a limited room for the identifier of a window, and when the one of
        /// the application does not fit it drops letters from the middle: the beginning and the
        /// end are what there is to compare.
        /// </remarks>
        public override bool Matches(WindowIdentity window)
        {
            ArgumentNullException.ThrowIfNull(window);

            if (IdOn(window) is not { } shown || shown.Length < ShortestRecognizable || shown.Length > Id.Length)
            {
                return false;
            }

            var fromStart = 0;

            while (fromStart < shown.Length && Same(shown[fromStart], Id[fromStart]))
            {
                fromStart++;
            }

            var fromEnd = 0;

            while (fromEnd < shown.Length && Same(shown[^(fromEnd + 1)], Id[^(fromEnd + 1)]))
            {
                fromEnd++;
            }

            return fromStart + fromEnd >= shown.Length;
        }

        /// <summary>Whether the window is one of a web application, whichever it is.</summary>
        internal static bool Owns(WindowIdentity window) => IdOn(window) is not null;

        internal static WebApp? FromWindow(WindowIdentity window) =>
            IdOn(window) is { Length: >= ShortestRecognizable } id ? new WebApp(id) : null;

        internal static WebApp? FromArguments(string arguments) =>
            CommandLine.OptionValue(arguments, "--app-id") is { } id && WholeId().IsMatch(id) ? new WebApp(id) : null;

        private static string? IdOn(WindowIdentity window)
        {
            var marker = window.WindowAppId?.IndexOf(Marker, StringComparison.OrdinalIgnoreCase) ?? -1;

            // What follows a further dot is the profile of the browser.
            return marker < 0 ? null : window.WindowAppId![(marker + Marker.Length)..].Split('.')[0];
        }

        private static bool Same(char left, char right) =>
            char.ToLowerInvariant(left) == char.ToLowerInvariant(right);

        [GeneratedRegex("^[a-p]{32}$", RegexOptions.IgnoreCase)]
        private static partial Regex WholeId();
    }

    /// <summary>An ordinary program, known by its path with the version numbers taken out.</summary>
    /// <param name="PathPattern">The path as <see cref="PathText.WithoutVersions" /> writes it.</param>
    public sealed record Desktop(string PathPattern) : ProgramIdentity
    {
        public override string Key => $"path:{PathPattern}";

        public override bool Matches(WindowIdentity window)
        {
            ArgumentNullException.ThrowIfNull(window);

            return !WebApp.Owns(window)
                && PathPattern.Equals(PathText.WithoutVersions(window.ProgramPath), StringComparison.OrdinalIgnoreCase);
        }

        /// <remarks>
        /// Several programs (Discord is one) start through an <c>Update.exe</c> that launches the
        /// real executable from an <c>app-version</c> folder beside it: the windows belong to the
        /// latter.
        /// </remarks>
        internal static Desktop FromLaunch(string path, string arguments)
        {
            var isUpdater = Path.GetFileName(path).Equals("Update.exe", StringComparison.OrdinalIgnoreCase);

            return isUpdater && CommandLine.OptionValue(arguments, "--processStart") is { Length: > 0 } started
                ? new Desktop($@"{PathText.WithoutVersions(path)[..^"\\Update.exe".Length]}\app-{PathText.AnyVersion}\{started}")
                : new Desktop(PathText.WithoutVersions(path));
        }
    }
}
