namespace Durak.Domain;

public abstract record GameEvent
{
    private GameEvent()
    {
    }

    public sealed record CardAttacked(PlayerId Player, Card Card) : GameEvent;

    public sealed record CardDefended(PlayerId Player, Card AttackCard, Card Card) : GameEvent;

    public sealed record CardTransferred(PlayerId Player, Card Card) : GameEvent;

    public sealed record CardTakenBack(PlayerId Player, Card Card) : GameEvent;

    public sealed record TakeDeclared(PlayerId Player) : GameEvent;

    public sealed record PlayerDone(PlayerId Player) : GameEvent;

    public sealed record TrickBeaten(int CardCount) : GameEvent;

    public sealed record CardsTaken(PlayerId Player, int CardCount) : GameEvent;

    public sealed record CardsDrawn(PlayerId Player, int CardCount) : GameEvent;

    public sealed record TurnChanged(PlayerId Attacker, PlayerId Defender) : GameEvent;

    public sealed record PlayerConceded(PlayerId Player) : GameEvent;

    public sealed record GameEnded(PlayerId? Loser) : GameEvent;
}
