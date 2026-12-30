namespace Durak.Contracts
{
    /// <summary>
    /// The body of <c>PUT /v1/looks</c>, as JSON with camelCase names: the look to use from now on instead of the one of its kind.
    /// The server answers 204 and sends <see cref="ProfileChanged"/>, or 400 when the player does not own the look.
    /// </summary>
    /// <param name="Look">A look the player owns.</param>
    public sealed record ChosenLook(LookId Look);
}
