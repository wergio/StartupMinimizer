using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var arguments = LaunchArguments.Read(args);

        using var instance = SingleInstance.Claim();

        if (!instance.IsTheOnlyInstance)
        {
            if (arguments.Origin == LaunchOrigin.User)
            {
                SingleInstance.AskTheRunningInstanceToShowItsSettings();
            }

            return;
        }

        var store = new SettingsStore();
        var settings = store.Load();
        UiText.Use(settings);

        using var environment = new WindowsEnvironment(arguments.SimulatesLogon);

        // Whether there is a logon to look after, and it is still going on.
        var watches = arguments.IsForALogon && environment.Now < environment.SessionLogonTime + settings.LongestWatch;
        var origin = arguments.Origin;

        using var log = new DiagnosticLog(store.FolderPath, starts: watches || origin == LaunchOrigin.System);
        environment.MadeToOpenMaximized += window => log.Note(UiText.LogMadeToOpenMaximized(window));
        environment.LeftOnScreen += window => log.Note(UiText.LogLeftOnScreen(window));
        log.Note(UiText.LogStarted(environment, origin, settings));

        if (!watches && origin == LaunchOrigin.System)
        {
            log.Note(UiText.LogTooLate);
            return;
        }

        using var notificationArea = new NotificationArea(
            store, environment, log, settings, origin, watches, learns: !arguments.SimulatesLogon);

        instance.AnswerSecondLaunchesBy(notificationArea.ShowSettings);

        Application.Run(notificationArea);
    }
}
