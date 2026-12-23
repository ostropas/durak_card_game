using Durak.Domain;

namespace Durak.Bots;

public static class IdleMove
{
    public static GameCommand? Choose(PlayerView view, IReadOnlyList<GameCommand> actions)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(actions);

        return view.Table.Count == 0
            ? EasyBot.Choose(view, actions)
            : actions.FirstOrDefault(action => action is GameCommand.Take or GameCommand.Done);
    }
}
