namespace Durak.Contracts
{
    /// <summary>
    /// A card back or a table felt; <see cref="LookRules"/> tells which.
    /// Values are part of the protocol: append only, card backs below <see cref="LookRules.FirstFelt"/> and felts from it on.
    /// </summary>
    public enum LookId
    {
        /// <summary>The card back every player has.</summary>
        EmeraldBack = 0,
        BurgundyBack = 1,
        MidnightBack = 2,
        WalnutBack = 3,
        FrostBack = 4,
        OnyxBack = 5,

        /// <summary>The felt every player has.</summary>
        GreenFelt = 100,
        WineFelt = 101,
        NavyFelt = 102,
        MossFelt = 103,
        TobaccoFelt = 104,
        GraphiteFelt = 105
    }
}
