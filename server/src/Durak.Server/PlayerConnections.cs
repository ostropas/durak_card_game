using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;

namespace Durak.Server;

internal sealed class PlayerConnections : IPlayerMessenger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<PlayerId, PlayerConnection> _connections = [];

    public void Add(PlayerId player, PlayerConnection connection)
    {
        PlayerConnection? replaced;
        lock (_gate)
        {
            replaced = _connections.GetValueOrDefault(player);
            _connections[player] = connection;
        }

        replaced?.Send(new Envelope(MessageType.SessionReplaced, 0, []));
        replaced?.Close(WebSocketCloseStatus.NormalClosure);
    }

    public void Remove(PlayerId player, PlayerConnection connection)
    {
        lock (_gate)
        {
            if (_connections.GetValueOrDefault(player) == connection)
            {
                _connections.Remove(player);
            }
        }
    }

    public void Send(PlayerId player, Envelope envelope)
    {
        Find(player)?.Send(envelope);
    }

    public void Disconnect(PlayerId player)
    {
        Find(player)?.Close(WebSocketCloseStatus.InternalServerError);
    }

    private PlayerConnection? Find(PlayerId player)
    {
        lock (_gate)
        {
            return _connections.GetValueOrDefault(player);
        }
    }
}
