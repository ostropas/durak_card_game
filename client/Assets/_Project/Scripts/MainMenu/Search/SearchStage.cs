namespace Durak.Client.MainMenu.Search
{
    public enum SearchStage
    {
        Idle,
        Looking,
        FoundPlayer,
        FoundBot,
        FoundWhileOffline,
        TableClosed,
        RatingTooLow,
        NotEnoughCoins
    }
}
