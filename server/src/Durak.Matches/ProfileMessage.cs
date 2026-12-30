using Durak.Contracts;

namespace Durak.Matches;

public static class ProfileMessage
{
    public static Envelope ToEnvelope(this PlayerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var changed = new ProfileChanged(
            profile.Nickname,
            profile.Coins,
            profile.Rating,
            profile.Version,
            profile.Avatar,
            profile.Crystals,
            profile.CardBack,
            profile.Felt);
        return new Envelope(MessageType.ProfileChanged, 0, ProtocolSerializer.Serialize(changed));
    }
}
