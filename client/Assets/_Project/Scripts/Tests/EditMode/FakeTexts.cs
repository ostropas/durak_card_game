using Durak.Client.Infrastructure.Localization;
using R3;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class FakeTexts : ITexts, ILanguageService
    {
        public const string FirstLanguage = "English";
        public const string NextLanguage = "Deutsch";

        private readonly ReactiveProperty<string> _language = new(FirstLanguage);

        public ReadOnlyReactiveProperty<string> Language => _language;

        public string Get(TextId id, params object[] arguments) => In(_language.Value, id, arguments);

        public void SelectNext() => _language.Value = NextLanguage;

        public static string In(string language, TextId id, params object[] arguments) =>
            arguments.Length == 0 ? $"{language} {id}" : $"{language} {id}({string.Join(", ", arguments)})";

        public static string Text(TextId id, params object[] arguments) => In(FirstLanguage, id, arguments);
    }
}
