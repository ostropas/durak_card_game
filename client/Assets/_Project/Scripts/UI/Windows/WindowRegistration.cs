using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.UI.Windows
{
    public static class WindowRegistration
    {
        public static void RegisterWindowService(this IContainerBuilder builder, RectTransform root) =>
            builder.RegisterEntryPoint<WindowService>().WithParameter(root);

        public static void RegisterWindow<TViewInterface, TView, TPresenter>(this IContainerBuilder builder, string address)
            where TView : Component, TViewInterface
            where TPresenter : IWindowPresenter =>
            builder.RegisterInstance<WindowDefinition>(new WindowDefinition<TViewInterface, TView, TPresenter>(address));
    }
}
