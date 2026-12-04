using MatchZy;

namespace MatchZy.Tests;

public class ReadyChatLogicTests
{
    [Theory]
    [InlineData("!r", true)]
    [InlineData("!R", true)]
    [InlineData(" !ready ", true)]
    [InlineData("/r", true)]
    [InlineData("!unready", false)]
    [InlineData("!NotReady", false)]
    [InlineData(".r", null)]          // handled by MatchZy's own chat commands
    [InlineData("r", null)]
    [InlineData("!", null)]
    [InlineData("!rs", null)]
    [InlineData("!r please", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseBangReadyCommand(string? message, bool? expected) =>
        Assert.Equal(expected, ReadyChatLogic.ParseBangReadyCommand(message));
}
