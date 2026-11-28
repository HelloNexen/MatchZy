using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;

namespace MatchZy
{
    // Veto choice ("veto_choice" in the match config): before the first ban or pick, one team decides whether it starts the
    // veto (.vetostart) or lets the other team start (.vetoswap). With "rps", the two captains first play Rock-Paper-Scissors
    // and the winner gets that choice. Without veto_choice the veto starts right away, as set by veto_first / veto_mode.
    public partial class MatchZy
    {
        public bool isRpsPending = false;
        public bool isVetoChoicePending = false;
        // The team ("team1" / "team2") that decides who starts the veto, once known.
        public string vetoChoiceTeam = VetoChoiceLogic.Team1;
        public Dictionary<string, string?> rpsMoves = new() { { VetoChoiceLogic.Team1, null }, { VetoChoiceLogic.Team2, null } };

        // True while the veto waits for Rock-Paper-Scissors or the start/swap choice: no ban, pick or side pick is allowed.
        public bool IsVetoChoiceStepPending() => isRpsPending || isVetoChoicePending;

        public void ResetVetoChoiceState()
        {
            isRpsPending = false;
            isVetoChoicePending = false;
            vetoChoiceTeam = VetoChoiceLogic.Team1;
            rpsMoves[VetoChoiceLogic.Team1] = null;
            rpsMoves[VetoChoiceLogic.Team2] = null;
        }

        private Team MatchzyTeamOf(string team) => team == VetoChoiceLogic.Team1 ? matchzyTeam1 : matchzyTeam2;

        // Called once the veto captains are known, instead of the first veto step.
        public void StartVetoOrChoice()
        {
            ResetVetoChoiceState();
            switch (matchConfig.VetoChoice)
            {
                case VetoChoiceLogic.Team1:
                case VetoChoiceLogic.Team2:
                    StartVetoChoice(matchConfig.VetoChoice);
                    break;
                case VetoChoiceLogic.Rps:
                    StartRps();
                    break;
                default:
                    HandleVetoStep();
                    break;
            }
        }

        /* Rock-Paper-Scissors */

        public void StartRps()
        {
            isRpsPending = true;
            rpsMoves[VetoChoiceLogic.Team1] = null;
            rpsMoves[VetoChoiceLogic.Team2] = null;
            PrintToAllChat(Localizer["matchzy.veto.rpsstart"]);
            PromptRpsCaptains();
        }

        private void PromptRpsCaptains()
        {
            foreach (string team in new[] { VetoChoiceLogic.Team1, VetoChoiceLogic.Team2 })
            {
                if (rpsMoves[team] != null) continue;
                int captain = EnsureVetoCaptain(team);
                if (captain == -1)
                {
                    Log($"[StartRps] No player left on {team} to play Rock-Paper-Scissors, aborting the veto.");
                    AbortVeto();
                    return;
                }
                PrintToPlayerChat(playerData[captain], Localizer["matchzy.veto.rpsprompt"]);
            }
        }

        // A move sent in chat. Only the captains count, and only in team chat: a move sent to all chat has already been read
        // by the other captain, so it is refused.
        public void HandleRpsMove(CCSPlayerController? player, string move, bool teamOnly)
        {
            if (player == null || !isVeto || !isRpsPending) return;
            string? team = null;
            if (player.UserId == EnsureVetoCaptain(VetoChoiceLogic.Team1)) team = VetoChoiceLogic.Team1;
            else if (player.UserId == EnsureVetoCaptain(VetoChoiceLogic.Team2)) team = VetoChoiceLogic.Team2;
            if (team == null) return;
            if (!teamOnly)
            {
                PrintToPlayerChat(player, Localizer["matchzy.veto.rpsteamchatonly"]);
                return;
            }
            if (rpsMoves[team] != null)
            {
                PrintToPlayerChat(player, Localizer["matchzy.veto.rpsalreadychosen"]);
                return;
            }

            rpsMoves[team] = move;
            // The move itself is only revealed once both captains have chosen.
            PrintToAllChat(Localizer["matchzy.veto.rpschoicemade", MatchzyTeamOf(team).teamName]);
            if (rpsMoves[VetoChoiceLogic.Team1] != null && rpsMoves[VetoChoiceLogic.Team2] != null) ResolveRps();
        }

        private void ResolveRps()
        {
            string move1 = rpsMoves[VetoChoiceLogic.Team1]!;
            string move2 = rpsMoves[VetoChoiceLogic.Team2]!;
            PrintToAllChat(Localizer["matchzy.veto.rpsreveal", matchzyTeam1.teamName, Localizer[$"matchzy.veto.rps.{move1}"].Value,
                matchzyTeam2.teamName, Localizer[$"matchzy.veto.rps.{move2}"].Value]);

            string? winner = VetoChoiceLogic.RpsWinner(move1, move2);
            if (winner == null)
            {
                PrintToAllChat(Localizer["matchzy.veto.rpstie"]);
                rpsMoves[VetoChoiceLogic.Team1] = null;
                rpsMoves[VetoChoiceLogic.Team2] = null;
                PromptRpsCaptains();
                return;
            }

            isRpsPending = false;
            PrintToAllChat(Localizer["matchzy.veto.rpswinner", MatchzyTeamOf(winner).teamName]);
            StartVetoChoice(winner);
        }

        /* Start / swap choice */

        public void StartVetoChoice(string team)
        {
            vetoChoiceTeam = team;
            isVetoChoicePending = true;
            PrintToAllChat(Localizer["matchzy.veto.choicepending", MatchzyTeamOf(team).teamName]);
            PromptVetoChoiceCaptain();
        }

        private void PromptVetoChoiceCaptain()
        {
            int captain = EnsureVetoCaptain(vetoChoiceTeam);
            if (captain == -1)
            {
                Log($"[StartVetoChoice] No player left on {vetoChoiceTeam} to choose who starts the veto, aborting the veto.");
                AbortVeto();
                return;
            }
            PrintToPlayerChat(playerData[captain], Localizer["matchzy.veto.choiceprompt", MatchzyTeamOf(VetoChoiceLogic.OtherTeam(vetoChoiceTeam)).teamName]);
        }

        [ConsoleCommand("css_vetostart", "Starts the veto (captain of the team that chooses who starts the veto)")]
        public void OnVetoStartCommand(CCSPlayerController? player, CommandInfo? command) => HandleVetoChoiceCommand(player, swap: false);

        [ConsoleCommand("css_vetoswap", "Lets the other team start the veto (captain of the team that chooses who starts the veto)")]
        public void OnVetoSwapCommand(CCSPlayerController? player, CommandInfo? command) => HandleVetoChoiceCommand(player, swap: true);

        private void HandleVetoChoiceCommand(CCSPlayerController? player, bool swap)
        {
            if (player == null || !isVeto || !isVetoChoicePending) return;
            if (player.UserId != EnsureVetoCaptain(vetoChoiceTeam))
            {
                PrintToPlayerChat(player, Localizer["matchzy.veto.choicenotyours", MatchzyTeamOf(vetoChoiceTeam).teamName]);
                return;
            }

            isVetoChoicePending = false;
            string startingTeam = swap ? VetoChoiceLogic.OtherTeam(vetoChoiceTeam) : vetoChoiceTeam;
            matchConfig.MapBanOrder = VetoChoiceLogic.WithStartingTeam(matchConfig.MapBanOrder, startingTeam);
            matchConfig.VetoFirst = startingTeam;
            Log($"[VetoChoice] {vetoChoiceTeam} chose {(swap ? "vetoswap" : "vetostart")}, {startingTeam} starts. Veto order: {string.Join(", ", matchConfig.MapBanOrder)}");

            if (swap)
                PrintToAllChat(Localizer["matchzy.veto.choseswap", MatchzyTeamOf(vetoChoiceTeam).teamName, MatchzyTeamOf(startingTeam).teamName]);
            else
                PrintToAllChat(Localizer["matchzy.veto.chosestart", MatchzyTeamOf(vetoChoiceTeam).teamName]);

            HandleVetoStep();
        }

        // A captain left while the veto waited for Rock-Paper-Scissors or the start/swap choice: ask the new captain.
        public void RepromptVetoChoiceStep()
        {
            if (isRpsPending) PromptRpsCaptains();
            else if (isVetoChoicePending) PromptVetoChoiceCaptain();
        }
    }
}
