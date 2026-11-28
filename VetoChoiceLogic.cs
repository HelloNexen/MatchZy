namespace MatchZy
{
    // Logic of the veto choice ("veto_choice" in the match config): a team, or the winner of Rock-Paper-Scissors, decides
    // whether it starts the veto or lets the other team start. This file must not depend on CounterStrikeSharp so that it
    // can be unit tested (see tests/).
    public static class VetoChoiceLogic
    {
        public const string Team1 = "team1";
        public const string Team2 = "team2";
        public const string Rps = "rps";

        public const string Rock = "rock";
        public const string Paper = "paper";
        public const string Scissors = "scissors";

        public static readonly string[] VetoChoiceValues = { Team1, Team2, Rps, "random" };

        // "random" is accepted as a synonym of "rps", the value G5V/G5API historically used for veto_first.
        public static string? NormalizeVetoChoice(string? value)
        {
            return (value ?? "").Trim().ToLowerInvariant() switch
            {
                Team1 => Team1,
                Team2 => Team2,
                Rps or "random" => Rps,
                _ => null,
            };
        }

        public static string OtherTeam(string team) => team == Team1 ? Team2 : Team1;

        // Reads a Rock-Paper-Scissors move from a chat message, in English or French, with or without a "." "!" or "/" prefix.
        // Only a message that is exactly one move counts, so normal sentences are never taken as a move.
        public static string? ParseRpsMove(string? message)
        {
            string word = (message ?? "").Trim().TrimStart('.', '!', '/').Trim().ToLowerInvariant();
            return word switch
            {
                "rock" or "pierre" => Rock,
                "paper" or "feuille" => Paper,
                "scissors" or "scissor" or "ciseaux" or "ciseau" => Scissors,
                _ => null,
            };
        }

        // The winning team ("team1" / "team2"), or null for a tie.
        public static string? RpsWinner(string team1Move, string team2Move)
        {
            if (team1Move == team2Move) return null;
            bool team1Wins = (team1Move == Rock && team2Move == Scissors)
                || (team1Move == Paper && team2Move == Rock)
                || (team1Move == Scissors && team2Move == Paper);
            return team1Wins ? Team1 : Team2;
        }

        // The team that acts first in a veto order ("team1_ban", "team2_pick", ...), or null if no step names a team.
        public static string? FirstActingTeam(IEnumerable<string> banOrder)
        {
            foreach (string step in banOrder)
            {
                if (step.StartsWith(Team1 + "_")) return Team1;
                if (step.StartsWith(Team2 + "_")) return Team2;
            }
            return null;
        }

        // The veto order with team1 and team2 exchanged in every step, so the other team acts first.
        public static List<string> SwapTeams(IEnumerable<string> banOrder)
        {
            return banOrder.Select(step =>
                step.StartsWith(Team1 + "_") ? Team2 + step[Team1.Length..]
                : step.StartsWith(Team2 + "_") ? Team1 + step[Team2.Length..]
                : step).ToList();
        }

        // The veto order to use so that startingTeam acts first. The order itself (a default one or veto_mode) is kept;
        // only the teams are exchanged when needed.
        public static List<string> WithStartingTeam(IEnumerable<string> banOrder, string startingTeam)
        {
            List<string> order = banOrder.ToList();
            string? first = FirstActingTeam(order);
            return first == null || first == startingTeam ? order : SwapTeams(order);
        }
    }
}
