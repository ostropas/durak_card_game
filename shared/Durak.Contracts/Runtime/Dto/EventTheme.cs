namespace Durak.Contracts
{
    /// <summary>The name and the picture an event goes by. Values are part of the protocol: append only. A client shows a theme it does not know as <see cref="Special"/>.</summary>
    public enum EventTheme
    {
        /// <summary>An event without a look of its own.</summary>
        Special = 0,
        Weekend = 1,
        Blitz = 2,
        HappyHour = 3
    }
}
