namespace MatchZy
{
    // Ready / unready typed with a CounterStrikeSharp chat trigger ("!r", "/ready"...).
    // This file must not depend on CounterStrikeSharp so that it can be unit tested (see tests/).
    public static class ReadyChatLogic
    {
        private static readonly HashSet<string> ReadyCommands = new() { "r", "ready" };
        private static readonly HashSet<string> UnreadyCommands = new() { "unready", "notready" };

        // true for a ready command, false for an unready command, null for anything else. Case and surrounding spaces are
        // ignored; a message with more than the command ("!r please") is not a command.
        public static bool? ParseBangReadyCommand(string? message)
        {
            string text = (message ?? "").Trim().ToLowerInvariant();
            if (text.Length < 2 || (text[0] != '!' && text[0] != '/')) return null;
            string command = text[1..];
            if (ReadyCommands.Contains(command)) return true;
            if (UnreadyCommands.Contains(command)) return false;
            return null;
        }
    }
}
