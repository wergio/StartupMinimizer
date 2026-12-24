namespace StartupMinimizer.Core.Tests;

public sealed class WatchEngineTests
{
    private const string Mail = @"C:\Mail\mail.exe";
    private const string Chat = @"C:\Chat\chat.exe";
    private const string Other = @"C:\Other\other.exe";

    private readonly FakeWindowsEnvironment desktop = new();

    private static WatchedProgram Program(string path, bool isExpected = true) =>
        new(Path.GetFileNameWithoutExtension(path), new ProgramIdentity.Desktop(path), isExpected);

    private WatchEngine Engine(params WatchedProgram[] programs) =>
        new(desktop, programs, TimeSpan.FromSeconds(180), mayWatch: true);

    private WatchEngine Engine(params string[] programs) => Engine([.. programs.Select(path => Program(path))]);

    [Fact]
    public void MinimizesAWindowAsSoonAsItAppears()
    {
        using var engine = Engine(Mail);

        Assert.True(desktop.IsMinimized(desktop.Open(Mail)));
    }

    [Fact]
    public void FindsAWindowNobodyReported()
    {
        var early = desktop.Open(Mail, reported: false);
        using var engine = Engine(Mail);

        engine.TimeAdvanced();

        Assert.True(desktop.IsMinimized(early));
    }

    [Fact]
    public void SaysItSawTheLogonOnlyWhenItLookedToTheEnd()
    {
        using var engine = Engine(Mail);
        desktop.Pass(15, engine);
        desktop.Open(Mail);
        Assert.False(engine.State.SawTheLogon);
        desktop.Pass(91, engine);
        Assert.True(engine.State.SawTheLogon);

        using var idle = Engine(Array.Empty<string>());
        desktop.Pass(5, idle);
        Assert.False(idle.State.SawTheLogon);
    }

    [Fact]
    public void LeavesTheOtherProgramsAlone()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Other);

        desktop.Pass(5, engine);

        Assert.False(desktop.IsMinimized(window));
    }

    [Fact]
    public void LeavesDialogsAndWindowsOffTheTaskbarAlone()
    {
        using var engine = Engine(Mail);

        desktop.Open(Mail, adjusted: window => window with { IsDialog = true });
        desktop.Open(Mail, adjusted: window => window with { HasTaskbarButton = false });
        desktop.Open(Mail, adjusted: window => window with { IsVisible = false });
        desktop.Pass(5, engine);

        Assert.Empty(desktop.Commands);
    }

    [Fact]
    public void InsistsWithAProgramThatPutsItsWindowBackUpWhileStarting()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(5, engine);
        desktop.Restore(window);
        desktop.Pass(1, engine);

        Assert.True(desktop.IsMinimized(window));
    }

    [Fact]
    public void DoesNotFightTheUserOverAWindow()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(9, engine);
        desktop.RestoreByHand(window);
        desktop.Pass(9, engine);

        Assert.False(desktop.IsMinimized(window));
    }

    [Fact]
    public void KeepsDownAWindowThatComesBackLateWithNobodyAtTheMouse()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(18, engine);
        desktop.Restore(window);
        desktop.Pass(1, engine);

        Assert.True(desktop.IsMinimized(window));

        // It is still at it, so it has not settled yet.
        desktop.Pass(15, engine);
        Assert.False(engine.IsOver);
    }

    [Fact]
    public void KeepsDownItsWindowsWellAfterAProgramHasSettled()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(60, engine);
        var later = desktop.Open(Mail);
        desktop.Restore(window);
        desktop.Pass(1, engine);

        Assert.True(desktop.IsMinimized(window));
        Assert.False(desktop.IsMinimized(later));
    }

    [Fact]
    public void LeavesToTheUserAWindowReopenedAfterItsProgramHasSettled()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(60, engine);
        desktop.RestoreByHand(window);
        desktop.Pass(20, engine);

        Assert.False(desktop.IsMinimized(window));
    }

    [Fact]
    public void MakesWindowsOpenMaximizedOnlyWhereItIsWantedAndPossible()
    {
        using var engine = Engine(Program(Mail), Program(Chat) with { OpensMaximized = false });

        var wanted = desktop.Open(Mail);
        desktop.Open(Chat);
        desktop.Open(Other);
        desktop.Open(Mail, adjusted: window => window with { CanBeMaximized = false });
        desktop.Open(Mail, adjusted: window => window with { IsPlaceholder = true });
        desktop.Open(Mail, adjusted: window => window with { IsMinimized = true });
        desktop.Pass(5, engine);

        Assert.Equal([wanted], desktop.MadeToOpenMaximized);
    }

    [Fact]
    public void TryingItNowMakesWindowsOpenMaximizedToo()
    {
        var mail = desktop.Open(Mail);
        desktop.Open(Chat);

        TestPass.Run(desktop, [Program(Mail), Program(Chat) with { OpensMaximized = false }]);

        Assert.Equal([mail], desktop.MadeToOpenMaximized);
    }

    [Fact]
    public void KnowsWhenItWillBeOver()
    {
        using var engine = Engine(Mail, Chat);
        var deadline = desktop.SessionLogonTime + TimeSpan.FromSeconds(180);

        var mail = desktop.Open(Mail);
        Assert.Equal(deadline, engine.State.EndsAt);

        desktop.Pass(10, engine);
        desktop.Open(Chat);
        var ends = desktop.Now + WatchEngine.KeptDownFor;
        desktop.Pass(30, engine);
        Assert.Equal(ends, engine.State.EndsAt);

        // Put off by a window that comes back up.
        desktop.Restore(mail);
        desktop.Pass(0.5, engine);
        ends = desktop.Now + WatchEngine.KeptDownFor;
        Assert.Equal(ends, engine.State.EndsAt);

        desktop.Pass(89.5, engine);
        Assert.False(engine.IsOver);
        desktop.Pass(0.5, engine);
        Assert.True(engine.IsOver);
        Assert.Equal(ends, desktop.Now);
    }

    [Fact]
    public void InsistsWithAProgramTooBusyToObey()
    {
        desktop.IsBusy = true;
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.Pass(15, engine);
        Assert.False(desktop.IsMinimized(window));

        desktop.IsBusy = false;
        desktop.Pass(2, engine);
        Assert.True(desktop.IsMinimized(window));
    }

    [Fact]
    public void InsistsEvenAfterNotHavingLookedForAWhile()
    {
        desktop.IsBusy = true;
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail);

        desktop.IsBusy = false;
        desktop.Skip(40);
        engine.TimeAdvanced();

        Assert.True(desktop.IsMinimized(window));
    }

    [Fact]
    public void DoesNotMinimizeWhatTheUserOpensFromAWindowBornMinimized()
    {
        using var engine = Engine(Mail);
        var window = desktop.Open(Mail, adjusted: window => window with { IsMinimized = true });

        desktop.Pass(9, engine);
        desktop.RestoreByHand(window);
        desktop.Pass(5, engine);

        Assert.Empty(desktop.Commands);
    }

    [Fact]
    public void GivesUpOnAWindowThatNeverObeysAndSaysWhy()
    {
        using var engine = Engine(Mail);
        var outcomes = new List<WindowOutcome>();
        engine.WindowConsidered += outcomes.Add;

        desktop.Open(Mail, isElevated: true);
        desktop.Pass(12, engine);

        Assert.Equal(4, desktop.Commands.Count);
        Assert.Equal(MinimizeOutcome.RefusedByElevatedProcess, outcomes[^1].Outcome);
    }

    [Fact]
    public void MinimizesTheSplashScreenAndTheWindowThatFollowsIt()
    {
        using var engine = Engine(Mail);

        desktop.Open(Mail);
        desktop.Pass(15, engine);

        Assert.True(desktop.IsMinimized(desktop.Open(Mail)));
    }

    [Fact]
    public void WaitsForTheWindowBehindAPlaceholderHoweverLongItTakes()
    {
        using var engine = Engine(Mail);

        var placeholder = desktop.Open(Mail, adjusted: window => window with { IsPlaceholder = true });
        Assert.True(desktop.IsMinimized(placeholder));

        desktop.Pass(45, engine);
        Assert.False(engine.IsOver);
        Assert.Empty(engine.StillAwaited);
        Assert.True(desktop.IsMinimized(desktop.Open(Mail)));

        // From here on it is a program like any other.
        desktop.Pass(91, engine);
        Assert.True(engine.IsOver);
    }

    [Fact]
    public void DoesNotWaitForeverBehindAPlaceholder()
    {
        using var engine = Engine(Mail);

        desktop.Open(Mail, adjusted: window => window with { IsPlaceholder = true });
        desktop.Pass(178, engine);

        Assert.True(engine.IsOver);
    }

    [Fact]
    public void LeavesAloneWhatTheUserOpensOnceAProgramHasSettled()
    {
        using var engine = Engine(Mail, Chat);

        desktop.Open(Mail);
        desktop.Pass(21, engine);

        Assert.True(engine.IsWatching);
        Assert.False(desktop.IsMinimized(desktop.Open(Mail)));
    }

    [Fact]
    public void WaitsForASlowProgramAndThenIsDone()
    {
        using var engine = Engine(Mail, Chat);

        desktop.Open(Mail);
        desktop.Pass(42, engine);

        Assert.Equal(["chat"], engine.StillAwaited.Select(program => program.Name));
        Assert.True(desktop.IsMinimized(desktop.Open(Chat)));

        desktop.Pass(89, engine);
        Assert.False(engine.IsOver);

        desktop.Pass(2, engine);
        Assert.True(engine.IsOver);
        Assert.False(desktop.IsListenedTo);
    }

    [Fact]
    public void DoesNotWaitForeverForAProgramThatNeverShowsUp()
    {
        using var engine = Engine(Mail);

        desktop.Pass(170, engine);
        Assert.False(engine.IsOver);

        // Counted from the logon, two seconds before this application got going.
        desktop.Pass(8, engine);
        Assert.True(engine.IsOver);
        Assert.False(desktop.IsMinimized(desktop.Open(Mail)));
    }

    [Fact]
    public void DoesNotWaitForAProgramThatIsNotGoingToStart()
    {
        using var engine = Engine(Program(Mail), Program(Chat, isExpected: false));

        desktop.Open(Mail);
        desktop.Pass(91, engine);

        Assert.True(engine.IsOver);
    }

    [Fact]
    public void HasNothingToDoWithNothingChosen()
    {
        using var engine = Engine(Array.Empty<WatchedProgram>());

        Assert.True(engine.IsOver);
        Assert.False(desktop.IsListenedTo);
    }

    [Fact]
    public void DoesNothingInARunThatDoesNotWatch()
    {
        using var engine = new WatchEngine(desktop, [Program(Mail)], TimeSpan.FromSeconds(180), mayWatch: false);

        desktop.Open(Mail);
        desktop.Pass(2, engine);

        Assert.Empty(desktop.Commands);
    }

    [Fact]
    public void FollowsAProgramChosenWhileWatching()
    {
        using var engine = Engine(Mail);

        engine.Follow([Program(Mail), Program(Chat)], TimeSpan.FromSeconds(180));

        Assert.True(desktop.IsMinimized(desktop.Open(Chat)));
    }

    [Fact]
    public void TryingItNowMinimizesWhatIsOpen()
    {
        var mail = desktop.Open(Mail);
        var chat = desktop.Open(Chat, isElevated: true);
        var other = desktop.Open(Other);

        var pass = TestPass.Run(desktop, [Program(Mail), Program(Chat)]);

        Assert.Equal(new TestPass(Asked: 2, Elevated: 1, AlreadyMinimized: 0), pass);
        Assert.True(desktop.IsMinimized(mail));
        Assert.DoesNotContain(other, desktop.Commands);
        Assert.Contains(chat, desktop.Commands);

        // Tried again, what went down is counted apart from what did not.
        Assert.Equal(new TestPass(Asked: 1, Elevated: 1, AlreadyMinimized: 1), TestPass.Run(desktop, [Program(Mail), Program(Chat)]));
    }
}
