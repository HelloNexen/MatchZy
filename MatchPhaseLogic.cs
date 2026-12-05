namespace MatchZy
{
    // What the match is doing, reported to the web panel (match_phase event) so that it can act on it, e.g. who may talk on
    // the teams' voice servers.
    public enum MatchPhase
    {
        // No live map: warmup, knife round, veto, post-game...
        None,
        // Rounds being played.
        Live,
        // A technical pause in effect: by a team (.tech / .pause), from the web panel or by an admin, after a round restore,
        // or a pause of the game not made by MatchZy (mp_pause_match).
        TechnicalPause,
        TacticalTimeout,
        Halftime,
        // Between regulation and the first overtime, and between overtimes.
        OvertimeBreak,
    }

    // What the game is doing right now, read every second and on round / pause events.
    public readonly record struct MatchPhaseInput(
        bool MatchLive,
        bool PostGame,
        bool HalftimePhase,
        bool FreezePeriod,
        bool MatchZyPaused,
        PauseType PauseType,
        bool TacticalTimeoutActive,
        bool GameWaitingForResume,
        int RoundsPlayed,
        int MaxRounds,
        bool OvertimeEnabled,
        int OvertimeMaxRounds);

    // This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public static class MatchPhaseLogic
    {
        // Rounds played at which a new overtime starts (the end of regulation included).
        public static bool IsOvertimeStart(int roundsPlayed, int maxRounds, bool overtimeEnabled, int overtimeMaxRounds)
        {
            if (!overtimeEnabled || maxRounds <= 0 || overtimeMaxRounds <= 0) return false;
            int overtimeRounds = roundsPlayed - maxRounds;
            return overtimeRounds >= 0 && overtimeRounds % overtimeMaxRounds == 0;
        }

        // Rounds played at which the teams switch sides (halftime of regulation or of an overtime).
        public static bool IsSideSwitch(int roundsPlayed, int maxRounds, bool overtimeEnabled, int overtimeMaxRounds)
        {
            if (maxRounds <= 0) return false;
            if (roundsPlayed == maxRounds / 2) return true;
            int overtimeHalf = overtimeMaxRounds / 2;
            return overtimeEnabled && overtimeHalf > 0 && roundsPlayed > maxRounds && (roundsPlayed - maxRounds) % overtimeHalf == 0;
        }

        public static MatchPhase Compute(MatchPhaseInput input)
        {
            if (!input.MatchLive || input.PostGame) return MatchPhase.None;

            // A pause only takes effect at freeze time: until then the round is played normally.
            if (input.FreezePeriod && input.MatchZyPaused && input.PauseType != PauseType.Tactical) return MatchPhase.TechnicalPause;
            if (input.HalftimePhase) return MatchPhase.Halftime;
            if (input.TacticalTimeoutActive) return MatchPhase.TacticalTimeout;
            if (input.FreezePeriod && IsOvertimeStart(input.RoundsPlayed, input.MaxRounds, input.OvertimeEnabled, input.OvertimeMaxRounds))
            {
                return MatchPhase.OvertimeBreak;
            }
            // The game paused on its own: mp_halftime_pausetimer / mp_overtime_halftime_pausetimer at a side switch is a
            // halftime, any other pause of the game (mp_pause_match not run by MatchZy) is a technical pause.
            if (input.FreezePeriod && input.GameWaitingForResume)
            {
                return IsSideSwitch(input.RoundsPlayed, input.MaxRounds, input.OvertimeEnabled, input.OvertimeMaxRounds)
                    ? MatchPhase.Halftime
                    : MatchPhase.TechnicalPause;
            }
            return MatchPhase.Live;
        }

        public static string ToEventName(MatchPhase phase)
        {
            return phase switch
            {
                MatchPhase.Live => "live",
                MatchPhase.TechnicalPause => "technical_pause",
                MatchPhase.TacticalTimeout => "tactical_timeout",
                MatchPhase.Halftime => "halftime",
                MatchPhase.OvertimeBreak => "overtime_break",
                _ => "none",
            };
        }
    }
}
