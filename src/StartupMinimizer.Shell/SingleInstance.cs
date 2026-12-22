using StartupMinimizer.Core;

namespace StartupMinimizer.Shell;

/// <summary>
/// The guarantee that this application never exists in two copies at once, and what the second
/// copy does instead: it asks the one already running to show its Settings, and goes (story 35
/// of the spec).
/// </summary>
/// <remarks>
/// Two watches would be two of everything — two system hooks, two icons in the notification
/// area, two windows each able to save a different list over the other — for a job that is
/// done once or not at all.
/// <para>
/// It holds both ends of the exchange, so that the name a launch claims and the name a launch
/// calls out to cannot drift apart. This is one of the pieces the spec leaves out of the
/// automated tests: it is an adapter over three calls to Windows, and it is verified by
/// starting the executable a second time.
/// </para>
/// </remarks>
internal sealed partial class SingleInstance : IDisposable
{
    /// <summary>
    /// The name the running instance claims. <c>Local\</c> is the namespace of the session,
    /// which is the right reach: fast user switching gives every session its own logon, its
    /// own Watch period and therefore its own instance.
    /// </summary>
    private const string ClaimName = @"Local\" + UiText.ProductName + ".SingleInstance";

    /// <summary>
    /// What a second launch says to the first. It is registered rather than picked, so that
    /// the number is the same in both processes and belongs to no other application: a window
    /// that never registered this name receives a number it does not know and ignores it.
    /// </summary>
    private const string ShowSettingsMessageName = UiText.ProductName + ".ShowSettings";

    private static readonly uint ShowSettingsMessage = RegisterWindowMessage(ShowSettingsMessageName);

    /// <summary>
    /// The claim itself, held for the life of the process. It is <see langword="null" /> when
    /// this run is not the one that holds it.
    /// </summary>
    private readonly Mutex? claim;

    /// <summary>
    /// The window second launches talk to, opened by the instance that holds the claim and by
    /// nobody else.
    /// </summary>
    private readonly Listener? listener;

    private SingleInstance(Mutex? claim, bool isTheOnlyInstance)
    {
        this.claim = claim;
        IsTheOnlyInstance = isTheOnlyInstance;

        // Opened here, in the same breath as the claim, and not once the application has
        // finished starting up: from the instant the name is taken a second launch can find it
        // taken and post its message, and a broadcast reaches the windows that exist when it
        // is sent. A window opened later would miss exactly the launches that arrive while
        // this instance is still getting up, which at logon is when they arrive.
        listener = isTheOnlyInstance ? new Listener() : null;
    }

    /// <summary>Whether this run is the one that may go on.</summary>
    public bool IsTheOnlyInstance { get; }

    /// <summary>
    /// Claims the name for this run, or finds it already taken. It is the first thing the
    /// application does: a launch that has nothing to do but pass a message on must not pay
    /// for the rest of the startup to find that out.
    /// </summary>
    public static SingleInstance Claim()
    {
        try
        {
            // Not owned: the name stays taken for as long as a handle to it is open, and this
            // run holds one until it goes. Owning it would add the abandoned-mutex case for
            // nothing, since nobody here ever waits on it.
            var claim = new Mutex(initiallyOwned: false, ClaimName, out var isTheOnlyInstance);

            if (isTheOnlyInstance)
            {
                return new SingleInstance(claim, isTheOnlyInstance: true);
            }

            claim.Dispose();

            return new SingleInstance(claim: null, isTheOnlyInstance: false);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException
            or WaitHandleCannotBeOpenedException
            or IOException)
        {
            // Windows would not say. This run goes on rather than not starting at all: the
            // cost of being wrong is a second icon in the notification area, and the cost of
            // the other answer is an application that does nothing at the logon it exists for.
            return new SingleInstance(claim: null, isTheOnlyInstance: true);
        }
    }

    /// <summary>
    /// Asks the instance already running to bring its Settings forward. What the user gets for
    /// their double click is that window, which is the visible effect story 36 of the spec
    /// asks for; this run is over as soon as the message is on its way.
    /// </summary>
    public static void AskTheRunningInstanceToShowItsSettings()
    {
        if (ShowSettingsMessage == 0)
        {
            return;
        }

        // The running instance is in the background and Windows does not let a background
        // process put its own window in front. This one may hand that right on, having been
        // started by whatever is in front; to which process it cannot say, not knowing where
        // the first instance is. When Windows refuses, what the user gets is a flashing
        // taskbar button instead of a window coming forward — Windows' own answer for a
        // background process, and still an answer.
        _ = AllowSetForegroundWindow(AnyProcess);

        // Broadcast, because the window that is listening belongs to another process and
        // nothing here knows its handle. Posted and not sent: this run has nothing to wait
        // for and should be gone before the user has let go of the mouse.
        _ = PostMessage(AllTopLevelWindows, ShowSettingsMessage, 0, 0);
    }

    /// <summary>
    /// Says what a second launch is to be answered with. It is the Settings of this instance,
    /// which is what the person who double clicked asked for.
    /// </summary>
    /// <remarks>
    /// It may be said after the window is already open, and this is why: the message a second
    /// launch posts waits in the queue of this thread until the message loop pumps it, and the
    /// loop starts later still. Nothing can be answered before <c>Application.Run</c>, so
    /// nothing needs answering before then.
    /// </remarks>
    public void AnswerSecondLaunchesBy(Action showSettings)
    {
        ArgumentNullException.ThrowIfNull(showSettings);

        if (listener is not null)
        {
            listener.ShowSettings = showSettings;
        }
    }

    /// <summary>
    /// Stops answering second launches and lets the name go. From here on a launch can become
    /// the instance that runs, which is why it happens once this one is on its way out and not
    /// a moment earlier.
    /// </summary>
    public void Dispose()
    {
        listener?.Dispose();

        // Letting the claim go is what frees the name: from here on a launch can become the
        // instance that runs.
        claim?.Dispose();
    }

    /// <summary>
    /// The window a second launch talks to. It exists for one message and is never shown: what
    /// the user sees when it arrives is the Settings window, opened by the application it
    /// belongs to.
    /// </summary>
    private sealed class Listener : NativeWindow, IDisposable
    {
        public Listener() =>

            // A top-level window, because a broadcast reaches those and not the message-only
            // kind, and a tool window, so that a window nobody ever shows cannot turn up in
            // the task switcher either.
            CreateHandle(new CreateParams { ExStyle = ToolWindow });

        /// <summary>
        /// What a message is answered with. It is set after the window is open and before the
        /// message loop starts, which is early enough: what arrives in between waits in the
        /// queue of this thread until the loop pumps it.
        /// </summary>
        public Action? ShowSettings { get; set; }

        public void Dispose() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            // The guard on zero is not ceremony: a name that failed to register leaves the
            // number at zero, which is WM_NULL, and every window is sent one of those.
            if (ShowSettingsMessage != 0 && (uint)m.Msg == ShowSettingsMessage)
            {
                ShowSettings?.Invoke();
            }

            base.WndProc(ref m);
        }
    }
}
