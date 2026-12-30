using System.Text.Json;

namespace Durak.Contracts.Tests;

public sealed class PublicProfileTests
{
    private static readonly JsonSerializerOptions AspNetCoreRequestOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void PublicProfile_ReadsTheAgreedJson()
    {
        var profile = JsonSerializer.Deserialize<PublicProfile>("""{"nickname":"Alice","avatar":3}""", AspNetCoreRequestOptions);

        Assert.Equal(new PublicProfile("Alice", AvatarId.Dancer), profile);
    }
}
