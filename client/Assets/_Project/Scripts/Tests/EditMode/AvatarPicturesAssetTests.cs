using System;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;

namespace Durak.Client.Tests.EditMode
{
    public sealed class AvatarPicturesAssetTests
    {
        private AvatarPictures _pictures;

        [SetUp]
        public void SetUp() => _pictures = AssetDatabase.LoadAssetAtPath<AvatarPictures>("Assets/_Project/Configs/UI/AvatarPictures.asset");

        [Test]
        public void EveryAvatar_HasItsOwnPicture([Values] AvatarId avatar) =>
            Assert.That(_pictures.Get(avatar).name, Is.EqualTo($"avatar_{avatar}".ToLowerInvariant()));

        [Test]
        public void Bot_HasItsOwnPicture() => Assert.That(_pictures.Get(null).name, Is.EqualTo("avatar_bot"));

        [Test]
        public void AvatarOfANewerServer_IsShownAsTheFirstOne() =>
            Assert.That(_pictures.Get((AvatarId)Enum.GetValues(typeof(AvatarId)).Length), Is.SameAs(_pictures.Get(AvatarId.Gentleman)));
    }
}
