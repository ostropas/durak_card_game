using Durak.Domain;
using Durak.Matches;

namespace Durak.Persistence;

public sealed record MatchReward(PlayerId Player, int RatingDelta, long Prize, PlayerProfile Profile);
