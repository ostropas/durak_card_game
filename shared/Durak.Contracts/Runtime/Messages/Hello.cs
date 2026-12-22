using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The first message on a connection, sent by the client.</summary>
    /// <param name="ProtocolVersion">The <see cref="Contracts.ProtocolVersion.Current"/> the client was built with.</param>
    /// <param name="IdToken">The player's Firebase ID token.</param>
    [MessagePackObject]
    public sealed record Hello(
        [property: Key(0)] int ProtocolVersion,
        [property: Key(1)] string IdToken)
    {
        /// <summary>Leaves the ID token out, so a logged message doesn't leak it.</summary>
        public override string ToString() => $"{nameof(Hello)} {{ {nameof(ProtocolVersion)} = {ProtocolVersion} }}";
    }
}
