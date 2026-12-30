namespace Durak.Contracts
{
    /// <summary>Tells the looks apart.</summary>
    public static class LookRules
    {
        /// <summary>Looks from this value on are felts, those below it card backs.</summary>
        public const int FirstFelt = 100;

        /// <summary>What the look changes.</summary>
        public static LookKind KindOf(LookId look) => (int)look < FirstFelt ? LookKind.CardBack : LookKind.Felt;
    }
}
