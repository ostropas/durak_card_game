using System.Collections.Generic;
using Durak.Client.Infrastructure.Mvp;
using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ViewPresenterRegistrationTests
    {
        public interface IFakeView
        {
        }

        public sealed class FakeView : MonoBehaviour, IFakeView
        {
        }

        public sealed class FakePresenter : IStartable
        {
            public FakePresenter(IFakeView view) => View = view;

            public IFakeView View { get; }

            public void Start()
            {
            }
        }

        private GameObject _viewObject;

        [SetUp]
        public void SetUp() => _viewObject = new GameObject("View");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_viewObject);

        [Test]
        public void RegisterViewPresenter_GivesThePresenterTheRegisteredView()
        {
            var view = _viewObject.AddComponent<FakeView>();
            var builder = new ContainerBuilder();
            builder.RegisterViewPresenter<IFakeView, FakeView, FakePresenter>(view);

            using var container = builder.Build();

            var presenters = container.Resolve<IReadOnlyList<IStartable>>();
            Assert.That(presenters, Has.Exactly(1).InstanceOf<FakePresenter>());
            Assert.That(((FakePresenter)presenters[0]).View, Is.SameAs(view));
        }
    }
}
