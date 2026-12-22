namespace StartupMinimizer.Core.Tests;

public class ScheduledTaskDefinitionTests
{
    private static ScheduledTaskDefinition? Parse(string triggers, string principal = "<UserId>me</UserId>") =>
        ScheduledTaskDefinition.Parse(
            $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers>{triggers}</Triggers>
              <Principals><Principal id="Author">{principal}</Principal></Principals>
              <Actions Context="Author">
                <Exec><Command>"C:\A B\x.exe"</Command><Arguments>/min</Arguments></Exec>
                <ComHandler><ClassId>x</ClassId></ComHandler>
              </Actions>
            </Task>
            """,
            account => account == "me");

    [Theory]
    [InlineData("<LogonTrigger/>", true)]
    [InlineData("<LogonTrigger><Enabled>true</Enabled><UserId>me</UserId></LogonTrigger>", true)]
    [InlineData("<LogonTrigger><Enabled>false</Enabled></LogonTrigger>", false)]
    [InlineData("<LogonTrigger><UserId>somebody</UserId></LogonTrigger>", false)]
    [InlineData("<CalendarTrigger/>", false)]
    [InlineData("", false)]
    public void KnowsWhetherTheLogonStartsIt(string triggers, bool expected) =>
        Assert.Equal(expected, Parse(triggers)!.StartsAtLogon);

    [Theory]
    [InlineData("<UserId>S-1-5-18</UserId>", false)]
    [InlineData("<UserId>somebody</UserId>", false)]
    [InlineData("<GroupId>S-1-5-32-545</GroupId>", true)]
    public void KnowsWhoseDesktopItRunsOn(string principal, bool expected) =>
        Assert.Equal(expected, Parse("<LogonTrigger/>", principal)!.StartsAtLogon);

    [Fact]
    public void ReadsWhatItLaunchesAndWithWhichRights()
    {
        var task = Parse("<LogonTrigger/>", "<UserId>me</UserId><RunLevel>HighestAvailable</RunLevel>")!;

        Assert.True(task.RunsElevated);
        Assert.Equal([new LaunchTarget("\"C:\\A B\\x.exe\"", "/min")], task.Launches);
    }

    [Fact]
    public void TextThatIsNotATaskIsNotRead() =>
        Assert.Null(ScheduledTaskDefinition.Parse("not xml", _ => true));
}
