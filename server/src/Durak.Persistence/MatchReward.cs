using Durak.Domain;

namespace Durak.Persistence;

public sealed record MatchReward(PlayerId Player, int RatingDelta, long Prize, PlayerProfile Profile);
