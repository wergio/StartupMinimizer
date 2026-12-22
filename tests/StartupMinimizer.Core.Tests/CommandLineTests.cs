namespace StartupMinimizer.Core.Tests;

public class CommandLineTests
{
    private static LaunchTarget Parse(string? text, params string[] files) =>
        CommandLine.Parse(text, path => files.Contains(path, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void ReadsAQuotedExecutable() =>
        Assert.Equal(new LaunchTarget(@"C:\A B\x.exe", "/tray \"y z\""), Parse("\"C:\\A B\\x.exe\" /tray \"y z\""));

    [Fact]
    public void FindsWhereAnUnquotedPathWithSpacesEnds() =>
        Assert.Equal(
            new LaunchTarget(@"C:\Program Files\Logi\LogiBolt.exe", "--startup"),
            Parse(@"C:\Program Files\Logi\LogiBolt.exe --startup", @"C:\Program Files\Logi\LogiBolt.exe"));

    [Fact]
    public void AddsTheExtensionWindowsWouldAdd() =>
        Assert.Equal(new LaunchTarget(@"C:\A B\x.exe", "-q"), Parse(@"C:\A B\x -q", @"C:\A B\x.exe"));

    [Theory]
    [InlineData(@"C:\Gone Away\x.exe -q", "-q")]
    [InlineData(@"C:\Gone Away\x.exe", "")]
    public void StillReadsTheExecutableOfAProgramThatIsGone(string text, string arguments) =>
        Assert.Equal(new LaunchTarget(@"C:\Gone Away\x.exe", arguments), Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void AnEmptyCommandLaunchesNothing(string? text) => Assert.Null(Parse(text).Executable);

    [Theory]
    [InlineData("--app-id=abc", "abc")]
    [InlineData("--x --app-id abc", "abc")]
    [InlineData("--app-id=\"a b\"", "a b")]
    [InlineData("--app-id", null)]
    [InlineData("--other=1", null)]
    public void ReadsTheValueOfAnOption(string arguments, string? value) =>
        Assert.Equal(value, CommandLine.OptionValue(arguments, "--app-id"));

    [Theory]
    [InlineData("/run /tn \"DS4Windows.exe_-1930375054\"", "DS4Windows.exe_-1930375054")]
    [InlineData("/query /tn X", null)]
    public void FindsTheTaskAShortcutRuns(string arguments, string? task) =>
        Assert.Equal(task, CommandLine.ScheduledTaskRunBy(new LaunchTarget(@"C:\Windows\system32\schtasks.exe", arguments)));

    [Theory]
    [InlineData("/c start \"\" \"C:\\A B\\x.exe\" -m \"y z\"", "-m \"y z\"")]
    [InlineData("/C start \"Title\" /min \"C:\\A B\\x.exe\"", "")]
    [InlineData("/d /c \"C:\\A B\\x.exe\"", "")]
    public void LooksInsideACommandPromptThatOnlyLaunchesAProgram(string arguments, string remaining) =>
        Assert.Equal(new LaunchTarget(@"C:\A B\x.exe", remaining), CommandLine.Unwrapped(new LaunchTarget("cmd.exe", arguments)));

    [Theory]
    [InlineData(@"/c C:\tools\backup.bat C:\A\x.exe")]
    [InlineData("/c del file")]
    [InlineData("")]
    public void LeavesAnyOtherCommandPromptAsItIs(string arguments)
    {
        var target = new LaunchTarget("cmd.exe", arguments);

        Assert.Equal(target, CommandLine.Unwrapped(target));
    }
}
