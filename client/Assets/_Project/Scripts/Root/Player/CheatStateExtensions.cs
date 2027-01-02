using System;

namespace Durak.Client.Root.Player
{
    public static class CheatStateExtensions
    {
        public static string ToText(this CheatState state) => state switch
        {
            CheatState.Ready => "Only a local server accepts cheats",
            CheatState.Sending => "Sending...",
            CheatState.Refused => "The server refused the cheat",
            CheatState.Unanswered => "The server did not answer",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null)
        };
    }
}
