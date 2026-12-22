namespace StartupMinimizer.Core.Tests;

/// <summary>
/// A program stays the same program when an update moves it, and two programs sharing an
/// executable stay two.
/// </summary>
public class ProgramIdentityTests
{
    private const string ChatAppId = "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App";
    private const string WebAppId = "kmhopmchchfpfdcdjodmpfaaphdclmlj";
    private const string Browser = @"C:\Program Files\Google\Chrome\Application\chrome.exe";

    private static ProgramIdentity Identity(string? executable, string arguments = "", string? appId = null) =>
        ProgramIdentity.Of(new LaunchTarget(executable, arguments, appId))
            ?? throw new InvalidOperationException("The target has no identity.");

    [Theory]
    [InlineData("2.2635.100.0")]
    [InlineData("2.2649.103.0")]
    [InlineData("3.0.0.0")]
    public void RecognizesAStoreAppWhateverItsVersion(string version)
    {
        var path = $@"C:\Program Files\WindowsApps\5319275A.WhatsAppDesktop_{version}_x64__cv1g1gvanyjgm\WhatsApp.Root.exe";

        Assert.True(Identity(null, appId: ChatAppId).Matches(new WindowIdentity(path, ProcessAppId: ChatAppId)));
        Assert.True(Identity(null, appId: ChatAppId).Matches(new WindowIdentity(path)));
        Assert.True(Identity(path).Matches(new WindowIdentity("other.exe", ProcessAppId: ChatAppId)));
    }

    [Fact]
    public void RecognizesTheWindowAStoreAppOpensThroughAnotherExecutable()
    {
        var webView = new WindowIdentity(
            @"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\159.0.4402.72\msedgewebview2.exe",
            ProcessAppId: ChatAppId);

        Assert.True(Identity(null, appId: ChatAppId).Matches(webView));
    }

    [Fact]
    public void ReadsTheFamilyOfAStoreAppFromItsExecutionAlias()
    {
        var teams = Identity(@"C:\Users\me\AppData\Local\Microsoft\WindowsApps\MSTeams_8wekyb3d8bbwe\ms-teams.exe");

        Assert.Equal("package:MSTeams_8wekyb3d8bbwe", teams.Key);
        Assert.True(teams.Matches(new WindowIdentity(null, ProcessAppId: "MSTeams_8wekyb3d8bbwe!MSTeams")));
    }

    [Fact]
    public void TellsApartTwoAppsOfTheSamePackage() =>
        Assert.False(Identity(null, appId: "Suite_8wekyb3d8bbwe!Mail")
            .Matches(new WindowIdentity(null, ProcessAppId: "Suite_8wekyb3d8bbwe!Calendar")));

    [Theory]
    [InlineData("Chrome._crx_kmhopmchchjodmpfaaphdclmlj")]
    [InlineData("Chrome._crx_kmhopmchchfpfdcdjodmpfaaphdclmlj")]
    [InlineData("Chrome._crx_kmhopmchchjodmpfaaphdclmlj.Profile1")]
    public void RecognizesAWebAppEvenWhenTheBrowserShortensItsIdentifier(string windowAppId)
    {
        var mail = Identity(
            @"C:\Program Files\Google\Chrome\Application\chrome_proxy.exe",
            $"--start-maximized --profile-directory=Default --app-id={WebAppId}");

        Assert.True(mail.Matches(new WindowIdentity(Browser, windowAppId)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Chrome")]
    [InlineData("Chrome._crx_")]
    [InlineData("Chrome._crx_kmhop")]
    [InlineData("Chrome._crx_aaaaaaaaaajodmpfaaphdclmlj")]
    public void AWebAppLeavesTheOtherWindowsOfTheBrowserAlone(string? windowAppId) =>
        Assert.False(Identity(Browser, $"--app-id={WebAppId}").Matches(new WindowIdentity(Browser, windowAppId)));

    [Fact]
    public void TheBrowserDoesNotClaimTheWindowsOfItsWebApps()
    {
        Assert.True(Identity(Browser).Matches(new WindowIdentity(Browser)));
        Assert.False(Identity(Browser).Matches(new WindowIdentity(Browser, "Chrome._crx_kmhopmchchjodmpfaaphdclmlj")));
    }

    [Fact]
    public void RecognizesAnOrdinaryProgramInstalledInAVersionedFolder()
    {
        var drive = Identity(@"C:\Program Files\Google\Drive File Stream\135.0.1.0\GoogleDriveFS.exe");

        Assert.True(drive.Matches(new WindowIdentity(@"c:\program files\google\drive file stream\136.2.0.0\googledrivefs.exe")));
        Assert.False(drive.Matches(new WindowIdentity(@"C:\Program Files\Google\Drive File Stream\136.2.0.0\crashpad.exe")));
    }

    [Fact]
    public void TellsApartFoldersNumberedWithoutBeingVersions() =>
        Assert.False(Identity(@"C:\Office\Office15\OUTLOOK.EXE").Matches(new WindowIdentity(@"C:\Office\Office16\OUTLOOK.EXE")));

    [Fact]
    public void FollowsAnUpdaterToTheProgramItStarts()
    {
        var chat = Identity(@"C:\Users\me\AppData\Local\Discord\Update.exe", "--processStart Discord.exe");

        Assert.True(chat.Matches(new WindowIdentity(@"C:\Users\me\AppData\Local\Discord\app-1.0.9163\Discord.exe")));
        Assert.False(chat.Matches(new WindowIdentity(@"C:\Users\me\AppData\Local\Discord\Update.exe")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sync.exe")]
    [InlineData(@"C:\Windows\system32\rundll32.exe")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    public void HasNoIdentityForWhatDoesNotSayWhoseWindowsWillOpen(string? executable) =>
        Assert.Null(ProgramIdentity.Of(new LaunchTarget(executable)));

    [Fact]
    public void NothingMatchesAWindowThatSaysNothing()
    {
        var silent = new WindowIdentity(null);

        Assert.False(Identity(Browser).Matches(silent));
        Assert.False(Identity(null, appId: ChatAppId).Matches(silent));
        Assert.False(Identity(Browser, $"--app-id={WebAppId}").Matches(silent));
    }
}
