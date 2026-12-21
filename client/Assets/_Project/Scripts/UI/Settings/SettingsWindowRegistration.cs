using Durak.Client.UI.Windows;
using VContainer;

namespace Durak.Client.UI.Settings
{
    public static class SettingsWindowRegistration
    {
        public const string Address = "Window_Settings";

        public static void RegisterSettingsWindow(this IContainerBuilder builder) =>
            builder.RegisterWindow<ISettingsView, SettingsView, SettingsPresenter>(Address);
    }
}
