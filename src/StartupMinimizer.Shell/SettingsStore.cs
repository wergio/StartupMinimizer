using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>Where the decisions of the user are kept between one run and the next.</summary>
internal sealed class SettingsStore
{
    public string FolderPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        UiText.ProductName);

    private string FilePath => Path.Combine(FolderPath, "settings.json");

    /// <remarks>
    /// A file that cannot be understood is set aside rather than written over: it holds choices
    /// somebody made.
    /// </remarks>
    public Settings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Settings.Default;
            }

            if (Settings.FromJson(File.ReadAllText(FilePath)) is { } settings)
            {
                return settings;
            }

            File.Move(FilePath, FilePath + ".unreadable", overwrite: true);
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            // Nothing is minimized, and the settings window shows that nothing is chosen.
        }

        return Settings.Default;
    }

    /// <returns>Why it could not be saved, or <see langword="null" /> when it was.</returns>
    public string? Save(Settings settings)
    {
        try
        {
            Directory.CreateDirectory(FolderPath);

            // Written beside and then moved, so that no interruption leaves half a file.
            var temporary = FilePath + ".saving";
            File.WriteAllText(temporary, settings.ToJson());
            File.Move(temporary, FilePath, overwrite: true);

            return null;
        }
        catch (Exception exception) when (StartupInventory.IsAccessProblem(exception))
        {
            return exception.Message;
        }
    }
}
