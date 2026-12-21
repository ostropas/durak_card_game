using R3;

namespace Durak.Client.UI.Widgets
{
    public interface ISwitchView
    {
        Observable<bool> Changed { get; }

        void SetOn(bool on, bool animate);
    }
}
