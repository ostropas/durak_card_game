using System;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;

namespace Durak.Client.MainMenu.Connection
{
    public static class ConnectionReason
    {
        public static TextId? OfOrNullWhenConnected(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connected => null,
            ConnectionStatus.Connecting => TextId.Connecting,
            ConnectionStatus.Retrying => TextId.NoConnectionRetrying,
            ConnectionStatus.SignInFailed => TextId.SignInFailed,
            ConnectionStatus.UpdateRequired => TextId.UpdateRequired,
            ConnectionStatus.SignedInElsewhere => TextId.SignedInElsewhere,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }
}
