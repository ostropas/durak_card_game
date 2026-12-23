using Durak.Contracts;

namespace Durak.Server;

internal sealed class RealtimeOptions
{
    public int MinProtocolVersion { get; init; } = ProtocolVersion.Current;

    public TimeSpan HelloDeadline { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan SilenceLimit { get; init; } = TimeSpan.FromSeconds(15);

    public int MaxMessageBytes { get; init; } = 8 * 1024;

    public int MaxMessagesPerSecond { get; init; } = 20;

    public int MaxQueuedMessages { get; init; } = 64;
}
