namespace Durak.Client.Gameplay.TurnTimer
{
    public interface ITurnTimerView
    {
        void Show(bool isPlayersTurn);
        void SetLeft(float share);
        void Hide();
    }
}
