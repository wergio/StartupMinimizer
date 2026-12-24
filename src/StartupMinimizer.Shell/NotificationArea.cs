using System.ComponentModel;
using System.Diagnostics;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// The running application: it starts the watch, says how it is going from the notification
/// area, and leaves when there is nothing left to do.
/// </summary>
/// <remarks>
/// Whoever started it decides who closes it: started by Windows it goes on its own, started by
/// the user it stays until told to go.
/// </remarks>
internal sealed class NotificationArea : ApplicationContext
{
    private const int UpdateEveryMilliseconds = 500;

    /// <summary>Before this, a notification would be lost in the noise of the logon.</summary>
    private static readonly TimeSpan AnnouncesAfter = TimeSpan.FromSeconds(20);

    /// <summary>The icon has to outlive the notification, which goes with it.</summary>
    private static readonly TimeSpan AnnouncementLasts = TimeSpan.FromSeconds(12);

    private readonly SettingsStore store;
    private readonly WindowsEnvironment environment;
    private readonly DiagnosticLog log;
    private readonly bool leavesByItself;
    private readonly bool learns;
    private readonly Watch watch;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = UpdateEveryMilliseconds };
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripItem settingsEntry;
    private readonly ToolStripItem logEntry;
    private readonly ToolStripItem exitEntry;
    private readonly Icon watchingIcon = EmbeddedIcon.LoadForNotificationArea(watching: true);
    private readonly Icon idleIcon = EmbeddedIcon.LoadForNotificationArea(watching: false);
    private readonly NotifyIcon icon;
    private readonly WindowsFormsSynchronizationContext thisThread = new();

    private Settings settings;
    private IReadOnlyList<StartupEntry> entriesOfThisLogon = [];
    private SettingsForm? settingsForm;
    private bool isReadingEntries;
    private IReadOnlyList<StartupEntry> toAnnounce = [];
    private DateTimeOffset? announcedAt;

    /// <param name="learns">
    /// Whether what happens is worth remembering: at a simulated logon nothing starts by itself.
    /// </param>
    public NotificationArea(
        SettingsStore store,
        WindowsEnvironment environment,
        DiagnosticLog log,
        Settings settings,
        LaunchOrigin origin,
        bool watches,
        bool learns)
    {
        this.store = store;
        this.environment = environment;
        this.log = log;
        this.settings = settings;
        leavesByItself = origin == LaunchOrigin.System;
        this.learns = learns && leavesByItself;

        // The rules as they are written are enough to start with: reading the entries takes a
        // moment, and the first windows are going up now.
        watch = new Watch(environment, log, ProgramRule.AsWritten(settings.Rules), settings.LongestWatch, watches);

        settingsEntry = menu.Items.Add(string.Empty, null, (_, _) => ShowSettings());
        logEntry = menu.Items.Add(string.Empty, null, (_, _) => OpenLog());
        menu.Items.Add(new ToolStripSeparator());
        exitEntry = menu.Items.Add(string.Empty, null, (_, _) => Exit());
        SpeakTheChosenLanguage();

        icon = new NotifyIcon { ContextMenuStrip = menu };
        icon.DoubleClick += (_, _) => ShowSettings();
        icon.BalloonTipClicked += (_, _) => ShowSettings();
        ShowState();
        icon.Visible = true;

        if (watches)
        {
            ReadEntries();
        }

        // Leaving is decided at a tick and never here: a context cannot end a message loop that
        // has not begun.
        timer.Tick += (_, _) => Tick();
        timer.Start();

        if (!leavesByItself)
        {
            ShowSettings();
            FollowTheFile();
        }
    }

    public void ShowSettings()
    {
        if (settingsForm is null)
        {
            settingsForm = new SettingsForm(settings, environment, Save, Remember);
            settingsForm.FormClosed += (_, _) =>
            {
                settingsForm = null;
                SpeakTheChosenLanguage();
            };
            settingsForm.Show();
        }

        if (settingsForm.WindowState == FormWindowState.Minimized)
        {
            settingsForm.WindowState = FormWindowState.Normal;
        }

        settingsForm.Activate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            watch.Dispose();
            timer.Dispose();
            icon.Dispose();
            menu.Dispose();
            watchingIcon.Dispose();
            idleIcon.Dispose();
            settingsForm?.Dispose();
            thisThread.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Tick()
    {
        Announce();
        ShowState();

        var isAnnouncing = toAnnounce.Count > 0 || environment.Now < announcedAt + AnnouncementLasts;

        if (leavesByItself && settingsForm is null && !isReadingEntries && !isAnnouncing && !watch.State.IsWatching)
        {
            Exit();
        }
    }

    private void ShowState()
    {
        var state = watch.State;

        icon.Icon = state.IsWatching ? watchingIcon : idleIcon;

        // Said only when it is what is going to happen.
        icon.Text = UiText.Tooltip(state, leavesByItself && settingsForm is null ? state.EndsAt - environment.Now : null);
    }

    /// <summary>
    /// Reads what is really going to start, on a thread of its own, while the watch goes on
    /// with the rules as they are written.
    /// </summary>
    private void ReadEntries()
    {
        isReadingEntries = true;

        var thread = new Thread(() =>
        {
            var entries = StartupInventory.Read().Entries;
            thisThread.Post(_ => EntriesWereRead(entries), null);
        })
        { IsBackground = true };

        // The shell objects that read shortcuts want an apartment of their own.
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void EntriesWereRead(IReadOnlyList<StartupEntry> entries)
    {
        isReadingEntries = false;
        entriesOfThisLogon = entries;

        var programs = ProgramRule.Resolve(settings.Rules, entries);

        watch.Follow(programs, settings.LongestWatch);
        log.Note(UiText.LogWatched(programs));

        if (settings.KnownEntries.Count > 0)
        {
            toAnnounce = [.. settings.NewAmong(entries)
                .Where(entry => !settings.AnnouncedEntries.Contains(entry.Id, StringComparer.OrdinalIgnoreCase))];
        }
    }

    /// <summary>Tells the user, once, about a program that has started starting by itself.</summary>
    private void Announce()
    {
        if (toAnnounce.Count == 0 || environment.Now < environment.SessionLogonTime + AnnouncesAfter)
        {
            return;
        }

        icon.ShowBalloonTip(10_000, UiText.ProductName, UiText.NewPrograms([.. toAnnounce.Select(ProgramNames.Of)]), ToolTipIcon.Info);

        // Should this not be written down, it is said again at the next logon.
        settings = settings with { AnnouncedEntries = [.. settings.AnnouncedEntries, .. toAnnounce.Select(entry => entry.Id)] };
        _ = store.Save(settings);

        toAnnounce = [];
        announcedAt = environment.Now;
    }

    /// <summary>
    /// Makes Windows start this application from where it is now, if its file was moved. Only
    /// when the user opens it: that is what says which copy is the one in use.
    /// </summary>
    private void FollowTheFile()
    {
        using var tasks = new ScheduledTasks();

        if (settings.StartsAtLogon && tasks.ThisApplicationHasMoved())
        {
            settingsForm?.Notify(tasks.StartThisApplicationAtLogon(starts: true) is { } refusal
                ? UiText.MoveNotFollowed(refusal)
                : UiText.MoveFollowed);
        }
    }

    /// <remarks>
    /// The settings window speaks the language being tried, which it may be closed without
    /// saving.
    /// </remarks>
    private void SpeakTheChosenLanguage()
    {
        UiText.Use(settings);

        settingsEntry.Text = UiText.SettingsMenu;
        logEntry.Text = UiText.LogMenu;
        exitEntry.Text = UiText.ExitMenu;
    }

    /// <returns>Whether the settings window may close.</returns>
    private bool Save(Settings edited, IReadOnlyList<StartupEntry> entries)
    {
        // What was observed while the window was open is not part of what was edited in it.
        edited = edited.WithObservationsOf(settings);

        if (store.Save(edited) is { } reason)
        {
            Warn(UiText.SaveFailed(reason));
            return false;
        }

        settings = edited;
        toAnnounce = [];
        watch.Follow(ProgramRule.Resolve(edited.Rules, entries), edited.LongestWatch);
        log.Note(UiText.LogSaved);

        using var tasks = new ScheduledTasks();

        if (tasks.StartThisApplicationAtLogon(edited.StartsAtLogon) is { } refusal)
        {
            Warn(UiText.AutostartFailed(refusal));
        }

        return true;
    }

    /// <summary>Writes down which programs have windows, for the list to tell them apart.</summary>
    private Settings Remember(IReadOnlyList<StartupEntry> entries, IReadOnlyCollection<WindowIdentity> windows)
    {
        var remembering = settings.Remembering(entries, windows);

        if (!ReferenceEquals(remembering, settings))
        {
            // Not being able to is no reason to bother anybody: it is seen again next time.
            settings = remembering;
            _ = store.Save(settings);
        }

        return settings;
    }

    /// <summary>Writes down which programs the logon left without a window, once it can be said.</summary>
    private void RememberLogon()
    {
        if (learns && entriesOfThisLogon.Count > 0 && watch.State.SawTheLogon)
        {
            settings = settings.RememberingLogon(entriesOfThisLogon, watch.WindowsLeft);
            _ = store.Save(settings);
        }
        else
        {
            _ = Remember(entriesOfThisLogon, watch.WindowsLeft);
        }
    }

    private void OpenLog()
    {
        if (!File.Exists(log.FilePath))
        {
            MessageBox.Show(UiText.NoLogYet, UiText.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            using var opened = Process.Start(new ProcessStartInfo(log.FilePath) { UseShellExecute = true });
        }
        catch (Win32Exception exception)
        {
            Warn(UiText.LogCouldNotBeOpened(exception.Message));
        }
    }

    private void Warn(string text) =>
        MessageBox.Show(settingsForm, text, UiText.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void Exit()
    {
        // Windows would leave the icon of a vanished process where it was.
        icon.Visible = false;
        RememberLogon();
        timer.Stop();
        watch.Dispose();
        log.Note(UiText.LogClosed);

        ExitThread();
    }
}
