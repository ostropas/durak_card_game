using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.Mvp
{
    public static class ViewPresenterRegistration
    {
        public static void RegisterViewPresenter<TViewInterface, TView, TPresenter>(this IContainerBuilder builder, TView view)
            where TView : Component, TViewInterface
        {
            builder.RegisterComponent(view).As<TViewInterface>();
            builder.RegisterEntryPoint<TPresenter>();
        }
    }
}
