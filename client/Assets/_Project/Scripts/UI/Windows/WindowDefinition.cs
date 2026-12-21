using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.UI.Windows
{
    public abstract class WindowDefinition
    {
        private protected WindowDefinition(Type presenterType, string address)
        {
            PresenterType = presenterType;
            Address = address;
        }

        public Type PresenterType { get; }
        public string Address { get; }

        internal abstract (IWindowPresenter Presenter, IDisposable Scope) Bind(IObjectResolver resolver, GameObject window);
    }

    // One closed generic type per window: VContainer rejects two collection entries with the same implementation type.
    internal sealed class WindowDefinition<TViewInterface, TView, TPresenter> : WindowDefinition
        where TView : Component, TViewInterface
        where TPresenter : IWindowPresenter
    {
        public WindowDefinition(string address) : base(typeof(TPresenter), address)
        {
        }

        internal override (IWindowPresenter Presenter, IDisposable Scope) Bind(IObjectResolver resolver, GameObject window)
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
