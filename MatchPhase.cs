using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;

namespace MatchZy;

// Reports the phase of the match (match_phase event, see MatchPhaseLogic) to the web panel, which uses it for instance to
// mute / unmute the teams on their voice servers. Checked every second and right away on round events.
public partial class MatchZy
{
    private const int MatchPhaseResendSeconds = 30;

    private (MatchPhase Phase, string Team, int MapNumber)? lastMatchPhase;
    private DateTime lastMatchPhaseSentUtc = DateTime.MinValue;

    private void StartMatchPhaseWatch()
    {
        AddTimer(1.0f, CheckMatchPhase, TimerFlags.REPEAT);
        RegisterEventHandler<EventRoundStart>((@event, info) => { CheckMatchPhase(); return HookResult.Continue; });
        RegisterEventHandler<EventRoundFreezeEnd>((@event, info) => { CheckMatchPhase(); return HookResult.Continue; });
        RegisterEventHandler<EventRoundEnd>((@event, info) => { CheckMatchPhase(); return HookResult.Continue; });
        RegisterEventHandler<EventRoundAnnounceLastRoundHalf>((@event, info) => { CheckMatchPhase(); return HookResult.Continue; });
        RegisterEventHandler<EventCsWinPanelMatch>((@event, info) => { CheckMatchPhase(); return HookResult.Continue; });
    }

    private static bool GetBoolConVar(string name, bool fallback)
    {
        try
        {
            var conVar = ConVar.Find(name);
            if (conVar == null) return fallback;
            try
            {
                return conVar.GetPrimitiveValue<bool>();
            }
            catch (Exception)
            {
                return conVar.GetPrimitiveValue<int>() != 0;
            }
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    private (MatchPhase Phase, string Team) ReadMatchPhase()
    {
        if (!isMatchSetup || !matchStarted || !isMatchLive || isPractice) return (MatchPhase.None, "none");
        var rules = GetGameRules();
        var input = new MatchPhaseInput(
            MatchLive: true,
            PostGame: rules.GamePhase == 5,
            HalftimePhase: rules.GamePhase == 4,
            FreezePeriod: rules.FreezePeriod,
            MatchZyPaused: isPaused,
            PauseType: currentPauseType,
            TacticalTimeoutActive: rules.FreezePeriod && (rules.CTTimeOutActive || rules.TerroristTimeOutActive),
            GameWaitingForResume: rules.MatchWaitingForResume,
            RoundsPlayed: rules.TotalRoundsPlayed,
            MaxRounds: GetIntConVar("mp_maxrounds", 24),
            OvertimeEnabled: GetBoolConVar("mp_overtime_enable", true),
            OvertimeMaxRounds: GetIntConVar("mp_overtime_maxrounds", 6));
        MatchPhase phase = MatchPhaseLogic.Compute(input);

        int teamNumber = 0;
        if (phase == MatchPhase.TechnicalPause && isPaused) teamNumber = pausingTeamNumber;
        else if (phase == MatchPhase.TacticalTimeout) teamNumber = ReadTacticalTimeouts()?.ActiveTeam ?? 0;
        return (phase, teamNumber == 1 ? "team1" : teamNumber == 2 ? "team2" : "none");
    }

    private void CheckMatchPhase()
    {
        try
        {
            var (phase, team) = ReadMatchPhase();
            int mapNumber = matchConfig.CurrentMapNumber;
            var current = (phase, team, mapNumber);
            bool changed = lastMatchPhase != current;
            // Nothing new: sent again now and then while live, in case the panel missed it.
            if (!changed && (phase == MatchPhase.None || DateTime.UtcNow - lastMatchPhaseSentUtc < TimeSpan.FromSeconds(MatchPhaseResendSeconds))) return;
            if ((lastMatchPhase == null && phase == MatchPhase.None) || liveMatchId < 0)
            {
                // Nothing to tell before the first live map, nor once the match is over or reset (the panel ends it).
                lastMatchPhase = current;
                return;
            }
            lastMatchPhase = current;
            lastMatchPhaseSentUtc = DateTime.UtcNow;

            var phaseEvent = new MatchZyMatchPhaseEvent
            {
                MatchId = liveMatchId,
                MapNumber = mapNumber,
                Phase = MatchPhaseLogic.ToEventName(phase),
                Team = team,
                RoundNumber = GetGameRules().TotalRoundsPlayed,
            };
            if (changed) Log($"[MatchPhase] {phaseEvent.Phase} (team: {team}, map: {mapNumber}, round: {phaseEvent.RoundNumber})");
            Task.Run(async () => await SendEventAsync(phaseEvent));
        }
        catch (Exception e)
        {
            Log($"[CheckMatchPhase FATAL] An error occurred: {e.Message}");
        }
    }
}
