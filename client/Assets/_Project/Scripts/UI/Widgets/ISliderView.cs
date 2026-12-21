using R3;

namespace Durak.Client.UI.Widgets
{
    public interface ISliderView
    {
        Observable<float> ValueChanged { get; }

        void SetValue(float value);
    }
}
