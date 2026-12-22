namespace StartupMinimizer.Core.Tests;

public class LaunchArgumentsTests
{
    [Theory]
    [InlineData("", LaunchOrigin.User, false)]
    [InlineData("--autostart", LaunchOrigin.System, true)]
    [InlineData("--simulate-logon", LaunchOrigin.User, true)]
    [InlineData("--AUTOSTART --simulate-logon", LaunchOrigin.System, true)]
    public void WatchesOnlyWhenItIsThereForALogon(string line, LaunchOrigin origin, bool isForALogon)
    {
        var arguments = LaunchArguments.Read(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.Equal(origin, arguments.Origin);
        Assert.Equal(isForALogon, arguments.IsForALogon);
    }
}
