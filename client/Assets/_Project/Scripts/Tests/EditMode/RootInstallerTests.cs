using System.Collections.Generic;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Root;
using Durak.Client.Root.Player;
using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Tests.EditMode
{
    public sealed class RootInstallerTests
    {
        private GameObject _rootObject;
        private GameObject _loadingScreenObject;
        private SceneCatalog _scenes;

        [SetUp]
        public void SetUp()
        {
            _rootObject = new GameObject("Root");
            _rootObject.SetActive(false);
            _rootObject.AddComponent<RootLifetimeScope>();

            _loadingScreenObject = new GameObject("LoadingScreen");
            _loadingScreenObject.SetActive(false);
            _loadingScreenObject.AddComponent<LoadingScreen>();

            _scenes = ScriptableObject.CreateInstance<SceneCatalog>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_rootObject);
            Object.DestroyImmediate(_loadingScreenObject);
            Object.DestroyImmediate(_scenes);
        }

        [Test]
        public void InstallRoot_ResolvesInitializationLogicAndItsSteps()
        {
            var builder = new ContainerBuilder();
            builder.InstallRoot(_rootObject.GetComponent<RootLifetimeScope>(), _scenes, _loadingScreenObject.GetComponent<LoadingScreen>());

            using var container = builder.Build();

            Assert.That(container.Resolve<IReadOnlyList<IAsyncStartable>>(), Has.Exactly(1).InstanceOf<InitializationLogic>());
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).InstanceOf<AddressablesInitializationStep>());
            Assert.That(container.Resolve<ILoadingScreen>(), Is.InstanceOf<LoadingScreen>());
            Assert.That(container.Resolve<IReadOnlyList<IInitializationStep>>(), Has.Exactly(1).InstanceOf<GuestProfileStep>());
            Assert.That(container.Resolve<IProfileModel>(), Is.SameAs(container.Resolve<ProfileModel>()));
            Assert.That(container.Resolve<IWalletModel>(), Is.SameAs(container.Resolve<WalletModel>()));
        }
    }
}
