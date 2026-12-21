using System;
using UnityEngine;
using VContainer;

namespace Durak.Client.UI.Windows
{
    public sealed class WindowDefinition
    {
        internal WindowDefinition(
            Type presenterType,
            string address,
            Func<IObjectResolver, GameObject, (IWindowPresenter Presenter, IDisposable Scope)> bind)
        {
            PresenterType = presenterType;
            Address = address;
            Bind = bind;
        }

        public Type PresenterType { get; }
        public string Address { get; }
        internal Func<IObjectResolver, GameObject, (IWindowPresenter Presenter, IDisposable Scope)> Bind { get; }
    }
}
