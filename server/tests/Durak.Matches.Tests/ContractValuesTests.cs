namespace Durak.Matches.Tests;

public sealed class ContractValuesTests
{
    [Fact]
    public void ContractEnums_NameTheSameValuesAsTheRules()
    {
        AssertSameValues<Domain.Suit, Contracts.Suit>();
        AssertSameValues<Domain.Rank, Contracts.Rank>();
        AssertSameValues<Domain.GamePhase, Contracts.MatchPhase>();
        AssertSameValues<Domain.RejectionReason, Contracts.RejectionReason>();
    }

    private static void AssertSameValues<TDomain, TContract>()
        where TDomain : struct, Enum
        where TContract : struct, Enum
    {
        Assert.Equal(
            Enum.GetValues<TDomain>().Select(value => (value.ToString(), Convert.ToInt32(value, null))),
            Enum.GetValues<TContract>().Select(value => (value.ToString(), Convert.ToInt32(value, null))));
    }
}
