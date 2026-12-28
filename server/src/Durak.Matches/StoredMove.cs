using Durak.Domain;

namespace Durak.Matches;

public sealed record StoredMove(int Seat, GameCommand? Command);
