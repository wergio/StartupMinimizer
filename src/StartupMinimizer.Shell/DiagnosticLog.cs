using System.Text;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// What the last watch did, one line for every window each time its outcome changes. The
/// application is gone a minute after the logon, and this is all that is left to ask.
/// </summary>
internal sealed class DiagnosticLog : IDisposable
{
    private readonly Dictionary<WindowHandle, (MinimizeOutcome Outcome, int Attempts)> written = [];

    /// <summary>The watch, the notification area and whoever waits for a program write from their own threads.</summary>
    private readonly Lock writing = new();

    private StreamWriter? writer;

    /// <param name="starts">
    /// Whether this run writes one. A run that only shows the settings must not erase the log
    /// the user opened it to read.
    /// </param>
    public DiagnosticLog(string folderPath, bool starts)
    {
        FilePath = Path.Combine(folderPath, "last-run.txt");

        if (!starts)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(folderPath);

            var file = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            writer = new StreamWriter(file, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)) { AutoFlush = true };
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            // The windows are minimized all the same.
        }
    }

    public string FilePath { get; }

    public void Record(WindowOutcome window)
    {
        // Every window of every program is looked at twice a second: only the ones that could
        // have been in the way are worth a line.
        if (!window.Window.IsVisible)
        {
            return;
        }

        var now = (window.Outcome, window.Attempts);

        if (written.TryGetValue(window.Window.Handle, out var last) && last == now)
        {
            return;
        }

        written[window.Window.Handle] = now;
        Note(UiText.LogWindow(window));
    }

    public void Note(string text)
    {
        lock (writing)
        {
            try
            {
                writer?.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {text}");
            }
            catch (IOException)
            {
                writer = null;
            }
        }
    }

    public void Dispose()
    {
        lock (writing)
        {
            try
            {
                writer?.Dispose();
            }
            catch (IOException)
            {
                // The last line of a file nobody can write to any more.
            }

            // A thread still waiting for a program may have something to say later.
            writer = null;
        }
    }
}
