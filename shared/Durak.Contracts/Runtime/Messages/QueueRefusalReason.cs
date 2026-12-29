namespace Durak.Contracts
{
    /// <summary>Why a <see cref="QueueJoin"/> was refused. Values are part of the protocol: append only.</summary>
    public enum QueueRefusalReason
    {
        /// <summary>The catalog has no such table now.</summary>
        TableClosed = 0,

        /// <summary>The player's rating is below <see cref="CatalogTable.MinRating"/>.</summary>
        RatingTooLow = 1,

        /// <summary>The player's coins do not cover <see cref="CatalogTable.Entry"/>.</summary>
        NotEnoughCoins = 2,

        /// <summary>The join named no table and the player has no running match to return to.</summary>
        NoRunningMatch = 3
    }
}
