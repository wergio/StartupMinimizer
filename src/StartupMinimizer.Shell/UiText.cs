using System.Globalization;
using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>Every word the user reads, in one place and in every language.</summary>
/// <remarks>
/// Read again each time it is shown, since the language can change while a window is open.
/// </remarks>
internal static class UiText
{
    public const string ProductName = "StartupMinimizer";
    public const string ClearFilter = "✕";

    /// <remarks>The version is written once, in Directory.Build.props.</remarks>
    public static string ProductAndVersion { get; } = $"{ProductName} {Application.ProductVersion}";

    /// <summary>The watch writes its log from a thread of its own.</summary>
    private static volatile Language language = Language.English;

    public static Language Language
    {
        get => language;
        set => language = value;
    }

    // The sources of the inventory, when one cannot be read.
    public static string RunKeys => Say("Chiavi Run del registro", "Registry Run keys");
    public static string StartupFolders => Say("Cartelle Esecuzione automatica", "Startup folders");
    public static string ScheduledTasks => Say("Attività pianificate", "Scheduled tasks");
    public static string PackagedApps => Say("App dello Store", "Store apps");

    // The settings window.
    public static string Instructions => Say(
        "Spunta i programmi che, all'accesso a Windows, devono partire con la finestra ridotta a icona.",
        "Tick the programs that should start with their window minimized when you sign in to Windows.");
    public static string ProgramColumn => Say("Programma", "Program");
    public static string MaximizeColumn => Say("Forza schermo intero", "Force full screen");
    public static string Yes => Say("Sì", "Yes");
    public static string No => Say("No", "No");
    public static string SourceColumn => Say("Avviato da", "Started by");
    public static string StateColumn => Say("Stato", "Status");
    public static string NowColumn => Say("Situazione attuale", "Right now");
    public static string WindowsColumn => Say("Finestre attuali", "Current windows");
    public static string Filter => Say("&Cerca:", "&Search:");
    public static string ClearFilterHint => Say("Azzera la ricerca (Esc)", "Clear the search (Esc)");
    public static string ShowSecondary => Say(
        "&Mostra anche servizi, programmi senza finestre e voci disattivate",
        "Also s&how services, programs without windows and disabled entries");
    public static string StartsAtLogon => Say(
        "&Avvia StartupMinimizer all'accesso a Windows (indispensabile per il funzionamento del programma)",
        "Start StartupMinimizer &when you sign in to Windows (required for the program to work)");
    public static string LongestWatch => Say(
        "&Durata massima sorveglianza dopo l'accesso (secondi):",
        "&Maximum watch time after sign-in (seconds):");
    public static string LanguageChoice => Say("&Lingua:", "&Language:");
    public static string ByHand => Say(
        "Un programma non è in elenco? Aggiungilo a mano:",
        "Is a program not in the list? Add it by hand:");
    public static string AddProgram => Say("A&ggiungi…", "A&dd…");
    public static string RemoveProgram => Say("&Rimuovi", "&Remove");
    public static string TestNow => Say(
        "&Prova ora a ridurre a icona i programmi spuntati",
        "&Try minimizing the ticked programs now");
    public static string Save => Say("Salva", "Save");
    public static string Cancel => Say("Annulla", "Cancel");
    public static string AddedByHand => Say("Aggiunto a mano", "Added by hand");
    public static string EntryIsGone => Say("Voce di avvio non più presente", "Startup entry no longer there");

    // The window for adding a program.
    public static string AddTitle => Say("Aggiungi un programma", "Add a program");
    public static string AddInstructions => Say(
        "Scegli una finestra aperta del programma, oppure cerca il file.",
        "Choose an open window of the program, or browse for its file.");
    public static string TitleColumn => Say("Finestra", "Window");
    public static string Browse => Say("&Sfoglia…", "&Browse…");
    public static string Add => Say("Aggiungi", "Add");
    public static string BrowseFilter => Say("Programmi e collegamenti", "Programs and shortcuts") + " (*.exe;*.lnk)|*.exe;*.lnk";
    public static string CannotBeRecognized => Say(
        "Le finestre di questo programma non si possono riconoscere: serve solo ad avviarne altri.",
        "The windows of this program cannot be recognized: it only serves to start others.");

    // The notification area.
    public static string SettingsMenu => Say("&Impostazioni", "&Settings");
    public static string LogMenu => Say("Apri il &registro dell'ultima esecuzione", "Open the &log of the last run");
    public static string ExitMenu => Say("&Esci", "E&xit");
    public static string NoLogYet => Say(
        "Non c'è ancora un registro: verrà scritto al prossimo accesso a Windows.",
        "There is no log yet: it will be written the next time you sign in to Windows.");

    // The log.
    public static string LogOver => Say(
        "Fatto: da qui in avanti nessuna finestra viene ridotta a icona.",
        "Done: from now on no window is minimized.");
    public static string LogClosed => Say("Applicazione chiusa.", "Application closed.");
    public static string LogTooLate => Say(
        "Accesso ormai lontano: non c'è nulla da fare.",
        "The sign-in was too long ago: there is nothing to do.");
    public static string LogSaved => Say("Impostazioni salvate.", "Settings saved.");

    /// <summary>Speaks the language the settings say, or the one of Windows.</summary>
    public static void Use(Settings settings) =>
        Language = settings.LanguageOn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>What a language calls itself, which is how who speaks it finds it.</summary>
    public static string NameOf(Language named) => named switch
    {
        Language.Italian => "Italiano",
        _ => "English",
    };

    public static string SaveFailed(string reason) =>
        Say("Impossibile salvare le impostazioni.", "The settings could not be saved.") + $"\n\n{reason}";

    public static string AutostartFailed(string reason) =>
        Say(
            "Le impostazioni sono salvate, ma non è stato possibile modificare l'avvio automatico.",
            "The settings are saved, but the automatic start could not be changed.") + $"\n\n{reason}";

    public static string MoveFollowed => Say(
        "Avvio automatico aggiornato alla nuova posizione del programma.",
        "The automatic start now points to the new place of the program.");

    public static string MoveNotFollowed(string reason) =>
        Say(
            "L'avvio automatico punta ancora alla vecchia posizione del programma: ",
            "The automatic start still points to the old place of the program: ") + reason;

    public static string LogCouldNotBeOpened(string reason) =>
        Say("Impossibile aprire il registro.", "The log could not be opened.") + $"\n\n{reason}";

    public static string SourceName(StartupSource source) => source switch
    {
        StartupSource.UserRunKey => Say("Registro (utente)", "Registry (user)"),
        StartupSource.MachineRunKey => Say("Registro (computer)", "Registry (computer)"),
        StartupSource.MachineRunKey32 => Say("Registro (computer, 32 bit)", "Registry (computer, 32-bit)"),
        StartupSource.PolicyRunKey => Say("Registro (criteri)", "Registry (policies)"),
        StartupSource.UserStartupFolder => Say("Esecuzione automatica", "Startup folder"),
        StartupSource.CommonStartupFolder => Say("Esecuzione automatica (tutti)", "Startup folder (all users)"),
        StartupSource.ScheduledTask => Say("Attività pianificata", "Scheduled task"),
        StartupSource.PackagedApp => Say("App dello Store", "Store app"),
        _ => source.ToString(),
    };

    public static string State(ProgramListRow row) => row switch
    {
        { Entry.IsEnabled: false } => Say("Disattivato in Windows", "Disabled in Windows"),
        { Entry.IsMissing: true } => Say("Il programma non esiste più", "The program no longer exists"),
        { Entry.RunsElevated: true } => Say("Amministratore: non riducibile", "Administrator: cannot be minimized"),
        { CanBeChosen: false } => Say("Finestre non riconoscibili", "Windows cannot be recognized"),
        { IsBackgroundOnly: true } => Say("Senza finestre: solo in background", "No windows: background only"),
        { OpensNothingAtLogon: true } => Say("Nessuna finestra dopo l'ultimo accesso", "No window after the last sign-in"),
        { IsNew: true } => Say("Nuovo: riducibile a icona", "New: can be minimized"),
        _ => Say("Riducibile a icona", "Can be minimized"),
    };

    public static string Now(ProgramPresence presence) => presence switch
    {
        { Open: 0, Minimized: 1 } => Say("Ridotta a icona", "Minimized"),
        { Open: 0, Minimized: > 1 } => Say("Ridotte a icona", "Minimized"),
        { Open: 1, Minimized: 0 } => Say("Aperta", "Open"),
        { Open: > 1, Minimized: 0 } => Say("Aperte", "Open"),
        { Windows: > 0 } => Say(
            $"{presence.Minimized} a icona, {presence.Open} aperte",
            $"{presence.Minimized} minimized, {presence.Open} open"),
        { IsRunning: true } => Say("In esecuzione, senza finestre", "Running, no windows"),
        { IsRunning: false } => Say("Non in esecuzione", "Not running"),
        _ => string.Empty,
    };

    public static string Shown(int shown, int all) => Say($"{shown} di {all}", $"{shown} of {all}");

    /// <summary>Every count that is not zero, or that there was nothing to count.</summary>
    public static string TestResult(TestPass pass)
    {
        var minimized = pass.Asked - pass.Elevated;
        var parts = new List<string>();

        if (minimized > 0)
        {
            parts.Add(Say($"Ridotte a icona: {minimized}.", $"Minimized: {minimized}."));
        }

        if (pass.AlreadyMinimized > 0)
        {
            parts.Add(Say($"Già ridotte a icona: {pass.AlreadyMinimized}.", $"Already minimized: {pass.AlreadyMinimized}."));
        }

        if (pass.Elevated > 0)
        {
            parts.Add(Say(
                $"Non riducibili perché di un amministratore: {pass.Elevated}.",
                $"Not possible because run as administrator: {pass.Elevated}."));
        }

        return parts.Count > 0
            ? string.Join(" ", parts)
            : Say("Nessuna finestra aperta dei programmi scelti.", "The chosen programs have no open window.");
    }

    public static string NewPrograms(IReadOnlyList<string> names)
    {
        var list = string.Join(", ", names);

        return Say(
            $"{(names.Count == 1 ? "Ora parte da solo anche" : "Ora partono da soli anche")}: {list}.\nFai clic qui per scegliere se ridurlo a icona.",
            $"{(names.Count == 1 ? "This now starts by itself too" : "These now start by themselves too")}: {list}.\nClick here to choose whether to minimize.");
    }

    /// <param name="state">How the watch is going.</param>
    /// <param name="closesIn">In how long the application closes by itself, if it does.</param>
    /// <remarks>Windows cuts it at 127 characters.</remarks>
    public static string Tooltip(WatchState state, TimeSpan? closesIn)
    {
        var text = state switch
        {
            { IsOver: true } => Say("in attesa del prossimo accesso", "waiting for the next sign-in"),
            { StillAwaited: [] } => Say("ultimi controlli", "last checks") + (closesIn is { } time ? ClosesIn(time) : string.Empty),
            _ => Say("in attesa di ", "waiting for ") + string.Join(", ", state.StillAwaited),
        };

        text = $"{ProductName}: {text}";

        return text.Length <= 127 ? text : text[..126] + "…";
    }

    private static string ClosesIn(TimeSpan time)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(time.TotalSeconds));

        return Say(
            $", si chiuderà fra {seconds} {(seconds == 1 ? "secondo" : "secondi")}",
            $", closing in {seconds} {(seconds == 1 ? "second" : "seconds")}");
    }

    public static string LogStarted(IWindowsEnvironment environment, LaunchOrigin origin, Settings settings)
    {
        var logon = environment.SessionLogonTime;
        var isAutomatic = origin == LaunchOrigin.System;

        return Say(
            $"Avvio {(isAutomatic ? "automatico" : "manuale")}. Accesso a Windows: {logon:dd/MM/yyyy HH:mm:ss}. Durata massima: {settings.LongestWatchSeconds} secondi.",
            $"{(isAutomatic ? "Automatic" : "Manual")} start. Signed in to Windows: {logon:yyyy-MM-dd HH:mm:ss}. Maximum duration: {settings.LongestWatchSeconds} seconds.");
    }

    public static string LogWatched(IReadOnlyList<WatchedProgram> programs) =>
        Say("Programmi seguiti: ", "Watched programs: ") + string.Join("; ", programs.Select(program =>
            $"{program.Name} [{program.Identity.Key}]{(program.IsExpected ? string.Empty : Say(" (non atteso)", " (not expected)"))}")) + ".";

    public static string LogNotSeen(IReadOnlyList<string> programs) =>
        Say("Non hanno aperto finestre: ", "Opened no window: ") + string.Join(", ", programs) + ".";

    public static string LogMadeToOpenMaximized(WindowHandle window) => Say(
        $"si riaprirà a schermo intero [{window}]",
        $"will open full screen [{window}]");

    public static string LogLeftOnScreen(WindowHandle window) => Say(
        $"il programma è occupato e la finestra è rimasta sullo schermo: tolta [{window}]",
        $"the program is busy and the window was left on the screen: taken away [{window}]");

    public static string LogWindow(WindowOutcome window)
    {
        var outcome = window.Outcome switch
        {
            MinimizeOutcome.NotWatched => Say("non scelta", "not chosen"),
            MinimizeOutcome.NotEligible => Say(
                "lasciata stare (finestra di dialogo o senza pulsante sulla barra)",
                "left alone (a dialog, or without a taskbar button)"),
            MinimizeOutcome.OpenedLater => Say(
                "lasciata stare (aperta dopo l'avvio del programma)",
                "left alone (opened after the program had started)"),
            MinimizeOutcome.Minimized => Say($"RIDOTTA A ICONA (tentativo {window.Attempts})", $"MINIMIZED (attempt {window.Attempts})"),
            MinimizeOutcome.AlreadyMinimized => Say("già ridotta a icona", "already minimized"),
            MinimizeOutcome.AlreadyHandled => Say("già trattata", "already dealt with"),
            MinimizeOutcome.ReopenedByUser => Say("lasciata aperta (riaperta dall'utente)", "left open (reopened by the user)"),
            MinimizeOutcome.Refused => Say("NON HA OBBEDITO", "DID NOT OBEY"),
            MinimizeOutcome.RefusedByElevatedProcess => Say(
                "NON HA OBBEDITO: il programma è avviato come amministratore",
                "DID NOT OBEY: the program runs as administrator"),
            _ => window.Outcome.ToString(),
        };

        var identity = window.Window.Identity;

        return $"{outcome} — {identity.ProcessAppId ?? identity.WindowAppId ?? Say("programma", "program")} — {identity.ProgramPath ?? "?"} [{window.Window.Handle}]";
    }

    /// <summary>One parameter for each language, so that none can be forgotten.</summary>
    private static string Say(string italian, string english) => language == Language.Italian ? italian : english;
}
