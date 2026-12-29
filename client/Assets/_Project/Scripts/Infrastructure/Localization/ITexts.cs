using R3;

namespace Durak.Client.Infrastructure.Localization
{
    public interface ITexts
    {
        ReadOnlyReactiveProperty<string> Language { get; }
        string Get(TextId id, params object[] arguments);
    }
}
