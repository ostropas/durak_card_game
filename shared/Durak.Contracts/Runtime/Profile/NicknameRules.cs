namespace Durak.Contracts
{
    /// <summary>The nicknames a player may choose. The client asks while the name is typed, the server before it stores one.</summary>
    public static class NicknameRules
    {
        /// <summary>The fewest characters of a nickname.</summary>
        public const int MinLength = 3;

        /// <summary>The most characters of a nickname.</summary>
        public const int MaxLength = 16;

        /// <summary>Whether the whole name may be stored.</summary>
        public static bool IsValid(string nickname)
        {
            if (nickname is null || nickname.Length < MinLength || nickname.Length > MaxLength || nickname.Trim().Length != nickname.Length)
            {
                return false;
            }

            foreach (var character in nickname)
            {
                if (!IsAllowed(character))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a name may contain the character: the letters the game's fonts have, digits, a space, and <c>. _ -</c>.</summary>
        public static bool IsAllowed(char character)
        {
            return character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '.' or '_' or '-'
                or (>= 'À' and <= 'ÿ' and not '×' and not '÷');
        }
    }
}
