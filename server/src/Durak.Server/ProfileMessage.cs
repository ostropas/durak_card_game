using Durak.Contracts;
using Durak.Persistence;

namespace Durak.Server;

internal static class ProfileMessage
{
    public static Envelope ToEnvelope(this PlayerProfile profile)
    {
        var changed = new ProfileChanged(profile.Nickname, profile.Coins, profile.Rating, profile.Version);
        return new Envelope(MessageType.ProfileChanged, 0, ProtocolSerializer.Serialize(changed));
    }
}
