namespace StartupMinimizer.Core.Tests;

public class ProgramPresenceTests
{
    private const string Drive = @"C:\Drive\135.0.1.0\drive.exe";

    private static readonly StartupEntry DriveEntry = new(
        StartupSource.UserRunKey, "Drive", new LaunchTarget(Drive), ProgramIdentity.Of(new LaunchTarget(Drive)), IsEnabled: true);

    private static ObservedWindow Window(string path, bool isMinimized = false, bool isVisible = true) =>
        new(new WindowHandle(1), new WindowIdentity(path), isVisible, false, true, isMinimized);

    private static ProgramListRow Row(Settings settings, params ObservedWindow[] windows)
    {
        var row = Assert.Single(ProgramListRow.Build([DriveEntry], settings));

        return row with { Presence = ProgramPresence.Of(row.Identity, windows, [new WindowIdentity(Drive)]) };
    }

    [Fact]
    public void CountsTheWindowsOfTheProgramAndNobodyElses() =>
        Assert.Equal(
            new ProgramPresence(true, Open: 1, Minimized: 2),
            ProgramPresence.Of(
                DriveEntry.Identity,
                [Window(Drive), Window(Drive, true), Window(Drive, true), Window(Drive, isVisible: false), Window(@"C:\other.exe")],
                []));

    [Fact]
    public void KnowsWhetherAProgramWithoutWindowsIsRunning()
    {
        Assert.Equal(true, ProgramPresence.Of(DriveEntry.Identity, [], [new WindowIdentity(Drive)]).IsRunning);
        Assert.Equal(false, ProgramPresence.Of(DriveEntry.Identity, [], [new WindowIdentity(@"C:\other.exe")]).IsRunning);
        Assert.Null(ProgramPresence.Of(new ProgramIdentity.WebApp("kmhopmchchfpfdcdjodmpfaaphdclmlj"), [], []).IsRunning);
        Assert.Equal(ProgramPresence.Unknown, ProgramPresence.Of(null, [Window(Drive)], []));
    }

    [Fact]
    public void KeepsOutOfSightAProgramThatOnlyWorksInTheBackground()
    {
        var row = Row(Settings.Default);

        Assert.True(row.IsBackgroundOnly);
        Assert.True(row.IsSecondary);
        Assert.False(Row(Settings.Default, Window(Drive)).IsBackgroundOnly);
    }

    [Fact]
    public void DoesNotTakeAProgramClosedToTheNotificationAreaForOne()
    {
        var settings = Settings.Default.Remembering([DriveEntry], [new WindowIdentity(@"C:\Drive\134.0.0.0\drive.exe")]);

        Assert.False(Row(settings).IsBackgroundOnly);
        Assert.Equal(settings.SeenWithWindows, Settings.FromJson(settings.ToJson())!.SeenWithWindows);
        Assert.Same(settings, settings.Remembering([DriveEntry], [new WindowIdentity(Drive)]));
    }

    [Fact]
    public void KeepsOutOfSightAProgramThatOpenedNothingAtLogon()
    {
        var settings = Settings.Default.RememberingLogon([DriveEntry], [new WindowIdentity(@"C:\other.exe")]);
        var row = Assert.Single(ProgramListRow.Build([DriveEntry], Settings.FromJson(settings.ToJson())!));

        Assert.True(row.OpensNothingAtLogon);
        Assert.True(row.IsSecondary);

        // A window is enough to change one's mind, now or remembered.
        Assert.False(Row(settings, Window(Drive)).IsSecondary);
        Assert.False(Row(settings.Remembering([DriveEntry], [new WindowIdentity(Drive)])).IsSecondary);
    }

    [Fact]
    public void ChangesItsMindAboutAProgramThatOnlyHadASplashScreen()
    {
        var mistaken = Settings.Default.Remembering([DriveEntry], [new WindowIdentity(Drive)]);
        var settings = mistaken.RememberingLogon([DriveEntry], []);

        Assert.False(Row(mistaken).IsSecondary);
        Assert.Empty(settings.SeenWithWindows);
        Assert.True(Row(settings).IsBackgroundOnly);
    }

    [Fact]
    public void ForgetsThePreviousLogonAtTheNext()
    {
        var settings = Settings.Default.RememberingLogon([DriveEntry], []);

        Assert.Empty(settings.RememberingLogon([DriveEntry], [new WindowIdentity(Drive)]).WithoutWindowsAtLogon);
        Assert.Empty(Settings.Default.RememberingLogon([DriveEntry with { IsEnabled = false }], []).WithoutWindowsAtLogon);
    }

    [Fact]
    public void KeepsOutOfSightAProgramThatIsNotThereAnyMore()
    {
        var gone = DriveEntry with { IsMissing = true };

        Assert.True(Assert.Single(ProgramListRow.Build([gone], Settings.Default)).IsSecondary);
        Assert.Empty(new Settings { KnownEntries = ["x"] }.NewAmong([gone]));
        Assert.False(Assert.Single(ProgramRule.Resolve([new ProgramRule("Drive", gone.Identity!, gone.Id)], [gone])).IsExpected);
    }

    [Fact]
    public void NeverHidesAProgramTheUserChose()
    {
        var settings = new Settings { Rules = [new ProgramRule("Drive", DriveEntry.Identity!, DriveEntry.Id)] };

        Assert.False(Row(settings).IsSecondary);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("DRIVE", true)]
    [InlineData("google dri", true)]
    [InlineData("dri goo", true)]
    [InlineData("attivita", true)]
    [InlineData("google dropbox", false)]
    public void FindsWhatIsTyped(string typed, bool expected) =>
        Assert.Equal(expected, TextFilter.Matches(typed, "Google Drive", null, "Attività"));
}
