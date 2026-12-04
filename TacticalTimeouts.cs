using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;

namespace MatchZy;

// Tactical timeouts are run by CS2 itself (.tac, the "timeout" vote, timeout_ct_start...), without MatchZy's pause logic, so
// they are watched every second to tell the web panel: game_paused / game_unpaused with pause_type "tactical", like the other
// pauses, and tactical_timeouts whenever the number used by a team changes.
public partial class MatchZy
{
    private readonly record struct TacticalTimeoutState(int ActiveTeam, TacticalTimeoutCount Team1, TacticalTimeoutCount Team2, bool Overtime)
    {
        public MatchZyTacticalTimeouts Counts => new()
        {
            Team1 = new MatchZyTimeoutCount { Used = Team1.Used, Max = Team1.Max },
            Team2 = new MatchZyTimeoutCount { Used = Team2.Used, Max = Team2.Max },
            Overtime = Overtime,
        };
    }

    // Last state sent; null when no match is live (the next live second sends the counts again).
    private TacticalTimeoutState? lastTacticalTimeoutState;

    private void StartTacticalTimeoutWatch()
    {
        AddTimer(1.0f, CheckTacticalTimeouts, TimerFlags.REPEAT);
    }

    // A new map starts with fresh timeouts: its counts are sent once it is live, and a timeout in progress is over.
    private void ResetTacticalTimeoutWatch()
    {
        lastTacticalTimeoutState = null;
    }

    private static int GetIntConVar(string name, int fallback)
    {
        try
        {
            return ConVar.Find(name)?.GetPrimitiveValue<int>() ?? fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    // The tactical timeouts of both teams right now, or null outside a live match.
    private TacticalTimeoutState? ReadTacticalTimeouts()
    {
        try
        {
            if (!isMatchSetup || !matchStarted || !isMatchLive || isPractice) return null;
            var rules = GetGameRules();
            bool overtime = PauseLogic.IsOvertime(rules.TotalRoundsPlayed, GetIntConVar("mp_maxrounds", 24));
            int max = overtime ? GetIntConVar("mp_team_timeout_ot_max", 1) : GetIntConVar("mp_team_timeout_max", 3);

            // The game counts timeouts per side: map them to the teams currently on each side.
            bool team1IsCT = !reverseTeamSides.TryGetValue("CT", out Team? ctTeam) || ctTeam == matchzyTeam1;
            var ct = PauseLogic.TacticalTimeoutsUsed(rules.CTTimeOuts, max);
            var t = PauseLogic.TacticalTimeoutsUsed(rules.TerroristTimeOuts, max);

            // A timeout called during a round only takes effect at the next freeze time.
            int activeTeam = 0;
            if (rules.FreezePeriod && rules.CTTimeOutActive) activeTeam = team1IsCT ? 1 : 2;
            else if (rules.FreezePeriod && rules.TerroristTimeOutActive) activeTeam = team1IsCT ? 2 : 1;

            return new TacticalTimeoutState(activeTeam, team1IsCT ? ct : t, team1IsCT ? t : ct, overtime);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void CheckTacticalTimeouts()
    {
        try
        {
            var state = ReadTacticalTimeouts();
            if (state == null)
            {
                lastTacticalTimeoutState = null;
                return;
            }
            var previous = lastTacticalTimeoutState;
            if (previous == state) return;
            lastTacticalTimeoutState = state;

            int mapNumber = matchConfig.CurrentMapNumber;
            int wasActive = previous?.ActiveTeam ?? 0;
            int isActive = state.Value.ActiveTeam;
            if (isActive != wasActive)
            {
                // A timeout ended (or the other team's started right after it).
                if (wasActive != 0) SendTacticalPauseEvent(false, wasActive, mapNumber, state.Value);
                if (isActive != 0) SendTacticalPauseEvent(true, isActive, mapNumber, state.Value);
                return;
            }

            var countsEvent = new MatchZyTacticalTimeoutsEvent
            {
                MatchId = liveMatchId,
                MapNumber = mapNumber,
                TacticalTimeouts = state.Value.Counts,
            };
            Task.Run(async () => await SendEventAsync(countsEvent));
        }
        catch (Exception e)
        {
            Log($"[CheckTacticalTimeouts FATAL] An error occurred: {e.Message}");
        }
    }

    private void SendTacticalPauseEvent(bool paused, int teamNumber, int mapNumber, TacticalTimeoutState state)
    {
        var pauseEvent = new MatchZyPauseEvent(paused ? "game_paused" : "game_unpaused")
        {
            MatchId = liveMatchId,
            MapNumber = mapNumber,
            Team = teamNumber == 1 ? "team1" : "team2",
            PauseType = PauseLogic.ToEventName(PauseType.Tactical),
            TacticalTimeouts = state.Counts,
        };
        Task.Run(async () => await SendEventAsync(pauseEvent));
    }
}
