using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches;

public interface IPlayerMessenger
{
    void Send(PlayerId player, Envelope envelope);

    void Disconnect(PlayerId player);
}
