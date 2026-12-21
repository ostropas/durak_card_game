namespace Durak.Client.Infrastructure.Haptics
{
    public interface IVibrator
    {
        void Vibrate(int milliseconds, int amplitude);
    }
}
