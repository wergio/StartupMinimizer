using System.Reflection;

namespace StartupMinimizer.Shell;

/// <summary>
/// Access to the icons embedded as assembly resources. There is no file sitting next to the
/// executable: distribution has to stay single-file, so there is no path an icon could be
/// missing from at run time.
/// </summary>
/// <remarks>
/// There are two of them, and what tells them apart is whether windows are being minimized
/// right now. It is deliberately not the Launch origin: what the user wants to read off the
/// icon is whether the application is working, however it started.
/// </remarks>
internal static class EmbeddedIcon
{
    /// <remarks>
    /// Must match the name of the file in <c>Assets</c>, which is what the shell project
    /// embeds each icon under. If the two diverge the application does not start at all, and
    /// the message says which name was expected.
    /// </remarks>
    private const string WatchingResourceName = "Watching.ico";

    /// <inheritdoc cref="WatchingResourceName" />
    private const string IdleResourceName = "Idle.ico";

    /// <summary>
    /// Loads the icon for the notification area at the system small-icon metric, which is what
    /// the notification area sizes its icons from and which grows with the DPI.
    /// </summary>
    /// <remarks>
    /// The metric is asked for and not obtained: where no embedded entry matches it, the
    /// largest entry that does not exceed it is handed back at its own size, and the scaling up
    /// to the metric is Windows' own, in the tray. On the 240 DPI screen this was measured on,
    /// the metric is 40 and what comes back is the 32 pixel entry. Adding the sizes the common
    /// display scalings ask for — 20, 24, 28, 40 — would make that scaling unnecessary, at
    /// something like 20 KB of executable per size, and the executable is meant to stay
    /// small, being a single file to copy around.
    /// </remarks>
    /// <param name="watching">
    /// Whether windows are being minimized right now. It is the whole of what the icon says,
    /// so it is the whole of what has to be handed over.
    /// </param>
    public static Icon LoadForNotificationArea(bool watching)
    {
        using var resource = OpenResource(watching ? WatchingResourceName : IdleResourceName);

        return new Icon(resource, SystemInformation.SmallIconSize);
    }

    /// <summary>
    /// Loads the icon of the product with every size it carries, for the windows of the
    /// application: a window asks for the small entry in its title bar and for the large one
    /// when the user cycles through open windows, and picks between them itself.
    /// </summary>
    /// <remarks>
    /// It is the watching icon, which is the face of the product and what File Explorer shows.
    /// A window is not the notification area: it belongs to the application and not to the
    /// state of a run, and a settings window whose icon greyed out halfway through would be
    /// saying something nobody asked it to say.
    /// <para>
    /// What it never picks is the 256 pixel entry, which is the one stored as PNG inside the
    /// file: this was measured, and asking for 48, 80, 128 or 256 all hand back the 48 pixel
    /// entry. That entry is there for the extra large views of File Explorer, which reads it
    /// through the Win32 resource and not through here.
    /// </para>
    /// </remarks>
    public static Icon LoadForWindow()
    {
        using var resource = OpenResource(WatchingResourceName);

        return new Icon(resource);
    }

    private static Stream OpenResource(string resourceName) =>
        typeof(EmbeddedIcon).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"The icon '{resourceName}' is not embedded in the executable.");
}
