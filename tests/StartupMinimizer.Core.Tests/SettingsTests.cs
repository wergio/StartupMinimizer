namespace StartupMinimizer.Core.Tests;

public class SettingsTests
{
    private static readonly ProgramIdentity ChatIdentity = new ProgramIdentity.Packaged("Chat_cv1g1gvanyjgm", "App");

    private static StartupEntry Entry(
        string name,
        StartupSource source = StartupSource.UserRunKey,
        bool isEnabled = true,
        bool elevated = false,
        string? path = null) =>
        new(source, name, new LaunchTarget(path ?? $@"C:\{name}.exe"), new ProgramIdentity.Desktop(path ?? $@"C:\{name}.exe"), isEnabled, elevated);

    [Fact]
    public void ReadsBackWhatItWrote()
    {
        var settings = new Settings
        {
            LongestWatchSeconds = 240,
            StartsAtLogon = false,
            Rules =
            [
                new ProgramRule("Chat", ChatIdentity, "UserStartupFolder:Chat"),
                new ProgramRule("Mail", new ProgramIdentity.WebApp("kmhopmchchfpfdcdjodmpfaaphdclmlj"), null, IsEnabled: false),
                new ProgramRule("Drive", new ProgramIdentity.Desktop(@"C:\Drive\*\drive.exe"), "UserRunKey:Drive", OpensMaximized: false),
                new ProgramRule("Teams", new ProgramIdentity.Packaged("MSTeams_8wekyb3d8bbwe", null), null),
            ],
            KnownEntries = ["UserRunKey:Drive"],
            AnnouncedEntries = ["UserRunKey:Other"],
        };

        var read = Settings.FromJson(settings.ToJson())!;

        Assert.Equal(settings.Rules, read.Rules);
        Assert.Equal(settings.KnownEntries, read.KnownEntries);
        Assert.Equal(settings.AnnouncedEntries, read.AnnouncedEntries);
        Assert.Equal((240, false), (read.LongestWatchSeconds, read.StartsAtLogon));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    public void SaysWhenTheTextIsNotASettingsFile(string text) => Assert.Null(Settings.FromJson(text));

    [Fact]
    public void KeepsTheRulesItUnderstandsAndADurationThatMakesSense()
    {
        var read = Settings.FromJson(
            """{"longestWatchSeconds":5,"rules":[{"name":"x","identity":"what?","enabled":true},{"name":"y","identity":"path:C:\\y.exe","enabled":true}]}""")!;

        Assert.Equal("y", Assert.Single(read.Rules).Name);

        // Not written by the first version: it is on until somebody turns it off.
        Assert.True(read.Rules[0].OpensMaximized);
        Assert.Equal(Settings.ShortestSeconds, read.LongestWatchSeconds);
    }

    [Fact]
    public void ARuleFollowsItsEntryWhereAnUpdateMovedIt()
    {
        var rule = new ProgramRule("Sync", new ProgramIdentity.Desktop(@"C:\Old\sync.exe"), "UserRunKey:Sync");

        var program = Assert.Single(ProgramRule.Resolve([rule], [Entry("Sync", path: @"D:\New\sync.exe")]));

        Assert.True(program.Identity.Matches(new WindowIdentity(@"D:\New\sync.exe")));
        Assert.True(program.IsExpected);
    }

    [Fact]
    public void ARuleWhoseEntryIsOffOrGoneIsWatchedButNotAwaited()
    {
        ProgramRule[] rules =
        [
            new("Off", new ProgramIdentity.Desktop(@"C:\Off.exe"), "UserRunKey:Off"),
            new("Gone", new ProgramIdentity.Desktop(@"C:\Gone.exe"), "UserRunKey:Gone"),
            new("ByHand", new ProgramIdentity.Desktop(@"C:\ByHand.exe"), null),
            new("Disabled", new ProgramIdentity.Desktop(@"C:\Disabled.exe"), null, IsEnabled: false),
        ];

        var programs = ProgramRule.Resolve(rules, [Entry("Off", isEnabled: false)]);

        Assert.Equal([("Off", false), ("Gone", false), ("ByHand", true)], programs.Select(program => (program.Name, program.IsExpected)));
    }

    [Fact]
    public void PointsOutWhatAppearedSinceTheUserLastChose()
    {
        var settings = new Settings { KnownEntries = ["UserRunKey:Old"] };

        StartupEntry[] entries =
        [
            Entry("Old"),
            Entry("New"),
            Entry("Off", isEnabled: false),
            Entry("Admin", elevated: true),
            Entry(@"\Vendor\Updater", StartupSource.ScheduledTask),
        ];

        Assert.Equal(["New"], ProgramListRow.Build(entries, settings).Where(row => row.IsNew).Select(row => row.Entry!.Name));
        Assert.DoesNotContain(ProgramListRow.Build(entries, Settings.Default), row => row.IsNew);
    }

    [Fact]
    public void KeepsOutOfSightWhatHasNoWindowsUnlessItWasChosen()
    {
        var settings = new Settings
        {
            Rules =
            [
                new ProgramRule("Off", new ProgramIdentity.Desktop(@"C:\Off.exe"), "UserRunKey:Off"),
                new ProgramRule("ByHand", ChatIdentity, null),
                new ProgramRule("Gone", ChatIdentity, "UserRunKey:Gone"),
            ],
        };

        var rows = ProgramListRow.Build(
            [
                Entry("Plain"),
                Entry("Off", isEnabled: false),
                Entry("Unused", isEnabled: false),
                Entry(@"\MyTask", StartupSource.ScheduledTask),
                Entry(@"\Vendor\Updater", StartupSource.ScheduledTask),
            ],
            settings);

        Assert.Equal(
            ["Plain", "Off", @"\MyTask", "ByHand", "Gone"],
            rows.Where(row => !row.IsSecondary).Select(row => row.Entry?.Name ?? row.Rule!.Name));
    }

    [Theory]
    [InlineData(null, "it", Language.Italian)]
    [InlineData(null, "en", Language.English)]
    [InlineData(null, "de", Language.English)]
    [InlineData(Language.English, "it", Language.English)]
    [InlineData(Language.Italian, "de", Language.Italian)]
    public void SpeaksTheLanguageChosenOrTheOneOfWindows(Language? chosen, string windows, Language expected)
    {
        var settings = Settings.FromJson(new Settings { Language = chosen }.ToJson())!;

        Assert.Equal(chosen, settings.Language);
        Assert.Equal(expected, settings.LanguageOn(windows));
    }

    [Fact]
    public void FollowsWindowsWhenTheSavedLanguageIsNotOneItSpeaks() =>
        Assert.Null(Settings.FromJson("""{ "version": 1, "longestWatchSeconds": 180, "startsAtLogon": true, "language": "xx" }""")!.Language);

    [Fact]
    public void TheTaskItRegistersStartsItAtTheLogonOfTheUserWithoutRights()
    {
        var task = ScheduledTaskDefinition.Parse(
            AutostartTask.Definition(@"C:\A & B\StartupMinimizer.exe", "S-1-5-21-1"),
            account => account == "S-1-5-21-1")!;

        Assert.True(task.StartsAtLogon);
        Assert.False(task.RunsElevated);
        Assert.Equal([new LaunchTarget(@"C:\A & B\StartupMinimizer.exe", "--autostart")], task.Launches);
        Assert.Equal(LaunchOrigin.System, LaunchArguments.Read(["--autostart"]).Origin);
    }

    [Theory]
    [InlineData(@"C:\Tools\StartupMinimizer.exe", false)]
    [InlineData(@"c:\tools\startupminimizer.EXE", false)]
    [InlineData(@"C:\Moved\StartupMinimizer.exe", true)]
    public void KnowsWhenItsFileWasMoved(string executablePath, bool expected)
    {
        var task = ScheduledTaskDefinition.Parse(
            AutostartTask.Definition(@"C:\Tools\StartupMinimizer.exe", "S-1-5-21-1"), _ => true)!;

        Assert.Equal(expected, AutostartTask.PointsElsewhere(task, executablePath));
    }

    [Fact]
    public void AWindowGivesTheIdentityThatRecognizesIt()
    {
        WindowIdentity[] windows =
        [
            new(@"C:\Chrome\chrome.exe", "Chrome._crx_kmhopmchchjodmpfaaphdclmlj"),
            new(@"C:\Chrome\chrome.exe"),
            new(@"C:\x\msedgewebview2.exe", ProcessAppId: "Chat_cv1g1gvanyjgm!App"),
        ];

        foreach (var window in windows)
        {
            var identity = ProgramIdentity.FromKey(ProgramIdentity.OfWindow(window)!.Key)!;

            Assert.Equal([window], windows.Where(identity.Matches));
        }
    }
}
