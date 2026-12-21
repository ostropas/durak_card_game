using System;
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
            where TPresenter : IWindowPresenter
        {
            builder.RegisterInstance(new WindowDefinition(typeof(TPresenter), address, Bind));

            static (IWindowPresenter, IDisposable) Bind(IObjectResolver resolver, GameObject window)
            {
                var view = window.GetComponent<TView>();
                var scope = resolver.CreateScope(windowBuilder =>
                {
                    windowBuilder.RegisterComponent(view).As<TViewInterface>();
                    windowBuilder.Register<TPresenter>(Lifetime.Singleton);
                });
                try
                {
                    return (scope.Resolve<TPresenter>(), scope);
                }
                catch
                {
                    scope.Dispose();
                    throw;
                }
            }
        }
    }
}
