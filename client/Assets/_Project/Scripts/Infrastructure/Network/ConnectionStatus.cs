namespace Durak.Client.Infrastructure.Network
{
    public enum ConnectionStatus
    {
        Connecting,
        Connected,
        Retrying,
        SignInFailed,
        UpdateRequired,
        SignedInElsewhere
    }
}
