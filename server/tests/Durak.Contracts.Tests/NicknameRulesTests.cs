namespace Durak.Contracts.Tests;

public sealed class NicknameRulesTests
{
    [Theory]
    [InlineData("Ann")]
    [InlineData("Guest 1234")]
    [InlineData("Jörg_Weiß-2.0")]
    [InlineData("SixteenLetters16")]
    public void NameWithinTheRules_IsValid(string nickname)
    {
        Assert.True(NicknameRules.IsValid(nickname));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Al")]
    [InlineData("SeventeenLetters7")]
    [InlineData(" Ann")]
    [InlineData("Ann ")]
    [InlineData("   ")]
    [InlineData("Аня")]
    [InlineData("Ann\nLee")]
    [InlineData("<b>Ann")]
    [InlineData("Ann×Lee")]
    [InlineData("Ann÷Lee")]
    [InlineData("Ann😀")]
    public void NameOutsideTheRules_IsNotValid(string? nickname)
    {
        Assert.False(NicknameRules.IsValid(nickname));
    }
}
