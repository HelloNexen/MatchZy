using MatchZy;

namespace MatchZy.Tests;

public class MatchPhaseLogicTests
{
    // Live map in regulation (MR24, MR6 overtimes), in freeze time of round 5, nothing going on.
    private static MatchPhaseInput Freeze(int roundsPlayed = 5) => new(
        MatchLive: true, PostGame: false, HalftimePhase: false, FreezePeriod: true, MatchZyPaused: false,
        PauseType: PauseType.None, TacticalTimeoutActive: false, GameWaitingForResume: false,
        RoundsPlayed: roundsPlayed, MaxRounds: 24, OvertimeEnabled: true, OvertimeMaxRounds: 6);

    [Fact]
    public void NoLiveMatchOrPostGameIsNone()
    {
        Assert.Equal(MatchPhase.None, MatchPhaseLogic.Compute(Freeze() with { MatchLive = false }));
        Assert.Equal(MatchPhase.None, MatchPhaseLogic.Compute(Freeze() with { PostGame = true }));
    }

    [Fact]
    public void RoundsAreLive()
    {
        Assert.Equal(MatchPhase.Live, MatchPhaseLogic.Compute(Freeze()));
        Assert.Equal(MatchPhase.Live, MatchPhaseLogic.Compute(Freeze() with { FreezePeriod = false }));
    }

    [Theory]
    [InlineData(PauseType.Technical)]
    [InlineData(PauseType.Admin)]
    [InlineData(PauseType.Backup)]
    public void PausesInEffectAreTechnical(PauseType type) =>
        Assert.Equal(MatchPhase.TechnicalPause, MatchPhaseLogic.Compute(Freeze() with { MatchZyPaused = true, PauseType = type }));

    [Fact]
    public void PauseCalledDuringARoundOnlyTakesEffectAtFreezeTime() =>
        Assert.Equal(MatchPhase.Live, MatchPhaseLogic.Compute(Freeze() with { FreezePeriod = false, MatchZyPaused = true, PauseType = PauseType.Technical }));

    [Fact]
    public void TacticalTimeoutAndHalftime()
    {
        Assert.Equal(MatchPhase.TacticalTimeout, MatchPhaseLogic.Compute(Freeze() with { TacticalTimeoutActive = true }));
        Assert.Equal(MatchPhase.Halftime, MatchPhaseLogic.Compute(Freeze(12) with { FreezePeriod = false, HalftimePhase = true }));
    }

    [Theory]
    [InlineData(24, true)]   // regulation over, first overtime
    [InlineData(30, true)]   // second overtime
    [InlineData(27, false)]  // halftime of the first overtime
    [InlineData(25, false)]
    public void FreezeTimeBeforeAnOvertime(int roundsPlayed, bool overtimeBreak) =>
        Assert.Equal(overtimeBreak ? MatchPhase.OvertimeBreak : MatchPhase.Live, MatchPhaseLogic.Compute(Freeze(roundsPlayed)));

    [Fact]
    public void NoOvertimeBreakWithoutOvertime() =>
        Assert.Equal(MatchPhase.Live, MatchPhaseLogic.Compute(Freeze(24) with { OvertimeEnabled = false }));

    [Theory]
    [InlineData(12, MatchPhase.Halftime)]        // mp_halftime_pausetimer
    [InlineData(27, MatchPhase.Halftime)]        // mp_overtime_halftime_pausetimer
    [InlineData(5, MatchPhase.TechnicalPause)]   // mp_pause_match not run by MatchZy
    public void GamePausedOnItsOwn(int roundsPlayed, MatchPhase expected) =>
        Assert.Equal(expected, MatchPhaseLogic.Compute(Freeze(roundsPlayed) with { GameWaitingForResume = true }));

    [Fact]
    public void EventNames()
    {
        Assert.Equal("technical_pause", MatchPhaseLogic.ToEventName(MatchPhase.TechnicalPause));
        Assert.Equal("overtime_break", MatchPhaseLogic.ToEventName(MatchPhase.OvertimeBreak));
        Assert.Equal("none", MatchPhaseLogic.ToEventName(MatchPhase.None));
    }
}
