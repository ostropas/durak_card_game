using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Looks;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Durak.Client.Tests.EditMode.ShopGoods;

namespace Durak.Client.Tests.EditMode
{
    public sealed class FeltPresenterTests
    {
        private ScopeLifetime _lifetime;
        private FakeProfileModel _profile;
        private FakeAssetProvider _assets;
        private LookPictures _pictures;
        private RawImage _felt;
        private Texture2D _navy;
        private Texture2D _wine;

        [SetUp]
        public void SetUp()
        {
            _lifetime = new ScopeLifetime();
            _profile = new FakeProfileModel(Using(LookId.NavyFelt));
            _pictures = Pictures();
            _navy = new Texture2D(1, 1);
            _wine = new Texture2D(1, 1);
            _assets = new FakeAssetProvider()
                .Add(_pictures.Get(LookId.NavyFelt).FeltAddress, _navy)
                .Add(_pictures.Get(LookId.WineFelt).FeltAddress, _wine);
            _felt = new GameObject("Felt", typeof(RawImage), typeof(FeltView)).GetComponent<RawImage>();
            var view = new SerializedObject(_felt.GetComponent<FeltView>());
            view.FindProperty("_felt").objectReferenceValue = _felt;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            Object.DestroyImmediate(_felt.gameObject);
            Object.DestroyImmediate(_navy);
            Object.DestroyImmediate(_wine);
        }

        [Test]
        public void TheFelt_FollowsTheProfile()
        {
            Initialize();
            Assert.That(_felt.texture, Is.SameAs(_navy));

            _profile.Value.Value = Using(LookId.WineFelt);

            Assert.That(_felt.texture, Is.SameAs(_wine));
        }

        [Test]
        public void AFeltReplacedWhileItLoads_IsNotShown()
        {
            var slow = _assets.Defer(_pictures.Get(LookId.NavyFelt).FeltAddress);
            Initialize();

            _profile.Value.Value = Using(LookId.WineFelt);
            slow.TrySetResult();

            Assert.That(_felt.texture, Is.SameAs(_wine));
        }

        [Test]
        public void AProfileWithTheSameFelt_LoadsNothing()
        {
            Initialize();

            _profile.Value.Value = new PlayerProfile("Alice", AvatarId.Dancer, 1200, felt: LookId.NavyFelt);

            Assert.That(_assets.Loads, Has.Count.EqualTo(1));
        }

        private void Initialize() =>
            new FeltPresenter(_felt.GetComponent<FeltView>(), _profile, _pictures, _assets, new Logger(new RecordingLogHandler()), _lifetime).Initialize();

        private static PlayerProfile Using(LookId felt) => new("Alice", AvatarId.Dancer, 1140, felt: felt);
    }
}
