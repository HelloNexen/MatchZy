using MatchZy;

namespace MatchZy.Tests;

public class VetoChoiceLogicTests
{
    [Theory]
    [InlineData("team1", "team1")]
    [InlineData(" Team2 ", "team2")]
    [InlineData("rps", "rps")]
    [InlineData("random", "rps")]
    [InlineData("RPS", "rps")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("knife", null)]
    public void NormalizesVetoChoice(string? value, string? expected) => Assert.Equal(expected, VetoChoiceLogic.NormalizeVetoChoice(value));

    [Theory]
    [InlineData("rock", "rock")]
    [InlineData("Pierre", "rock")]
    [InlineData(".paper", "paper")]
    [InlineData("!feuille", "paper")]
    [InlineData("/ciseaux", "scissors")]
    [InlineData("ciseau", "scissors")]
    [InlineData("SCISSORS", "scissors")]
    [InlineData("  .rock  ", "rock")]
    [InlineData("rock on", null)]
    [InlineData(".r", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParsesRpsMoves(string? message, string? expected) => Assert.Equal(expected, VetoChoiceLogic.ParseRpsMove(message));

    [Theory]
    [InlineData("rock", "scissors", "team1")]
    [InlineData("paper", "rock", "team1")]
    [InlineData("scissors", "paper", "team1")]
    [InlineData("scissors", "rock", "team2")]
    [InlineData("rock", "paper", "team2")]
    [InlineData("paper", "scissors", "team2")]
    [InlineData("rock", "rock", null)]
    [InlineData("paper", "paper", null)]
    public void FindsRpsWinner(string move1, string move2, string? expected) => Assert.Equal(expected, VetoChoiceLogic.RpsWinner(move1, move2));

    [Fact]
    public void FindsFirstActingTeam()
    {
        Assert.Equal("team2", VetoChoiceLogic.FirstActingTeam(new[] { "team2_ban", "team1_ban" }));
        Assert.Null(VetoChoiceLogic.FirstActingTeam(Array.Empty<string>()));
    }

    [Fact]
    public void SwapsTeams()
    {
        Assert.Equal(new[] { "team2_ban", "team1_ban", "team2_pick", "team1_pick" },
            VetoChoiceLogic.SwapTeams(new[] { "team1_ban", "team2_ban", "team1_pick", "team2_pick" }));
    }

    [Fact]
    public void KeepsOrderWhenTheChosenTeamAlreadyStarts()
    {
        var order = new[] { "team1_ban", "team2_ban", "team1_pick" };
        Assert.Equal(order, VetoChoiceLogic.WithStartingTeam(order, "team1"));
    }

    [Fact]
    public void SwapsOrderWhenTheOtherTeamMustStart()
    {
        // A BO3 veto order (veto_mode), kept as written, with team2 acting first.
        var order = new[] { "team1_ban", "team2_ban", "team1_pick", "team2_pick", "team1_ban", "team2_ban" };
        Assert.Equal(new[] { "team2_ban", "team1_ban", "team2_pick", "team1_pick", "team2_ban", "team1_ban" },
            VetoChoiceLogic.WithStartingTeam(order, "team2"));
    }

    [Fact]
    public void OtherTeam()
    {
        Assert.Equal("team2", VetoChoiceLogic.OtherTeam("team1"));
        Assert.Equal("team1", VetoChoiceLogic.OtherTeam("team2"));
    }
}
