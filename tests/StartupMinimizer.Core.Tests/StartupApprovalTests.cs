namespace StartupMinimizer.Core.Tests;

public class StartupApprovalTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[0], true)]
    [InlineData(new byte[] { 2, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0 }, true)]
    [InlineData(new byte[] { 3, 0, 0 }, false)]
    [InlineData(new byte[] { 7, 0, 0 }, false)]
    public void ReadsWhatTheUserDecidedInTaskManager(byte[]? record, bool expected) =>
        Assert.Equal(expected, StartupApproval.IsEnabled(record));
}
