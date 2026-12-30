using System;
using System.Linq;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using static Durak.Client.Tests.EditMode.ShopGoods;

namespace Durak.Client.Tests.EditMode
{
    public sealed class LookPicturesAssetTests
    {
        private LookPictures _pictures;

        [SetUp]
        public void SetUp() => _pictures = Pictures();

        [Test]
        public void EveryLook_HasAPictureAndANameOfItsOwn()
        {
            var looks = (LookId[])Enum.GetValues(typeof(LookId));

            Assert.That(looks.Where(look => !_pictures.Has(look)), Is.Empty);
            Assert.That(looks.Select(look => _pictures.Get(look).Name.ToString()), Is.EqualTo(looks.Select(look => look.ToString())));
            Assert.That(looks.Select(look => _pictures.Get(look).Picture), Has.All.Not.Null);
            Assert.That(looks.Select(look => _pictures.Get(look).Picture), Is.Unique);
        }

        [Test]
        public void EveryFelt_IsLoadedOnItsOwn()
        {
            var entries = AddressableAssetSettingsDefaultObject.Settings.groups.SelectMany(group => group.entries).ToArray();
            var felts = ((LookId[])Enum.GetValues(typeof(LookId))).Where(look => LookRules.KindOf(look) == LookKind.Felt).ToArray();

            Assert.That(felts.Select(felt => _pictures.Get(felt).FeltAddress), Is.Unique);
            foreach (var felt in felts)
            {
                var address = _pictures.Get(felt).FeltAddress;
                var entry = entries.SingleOrDefault(found => found.address == address);
                Assert.That(entry, Is.Not.Null, $"{felt} has no Addressables entry {address}");
                Assert.That(AssetDatabase.GetMainAssetTypeAtPath(entry.AssetPath), Is.EqualTo(typeof(Texture2D)), address);
            }
        }

        [Test]
        public void ALookOfANewerServer_IsShownAsTheOneEveryPlayerHas()
        {
            Assert.That(_pictures.Has((LookId)99), Is.False);
            Assert.That(_pictures.Get((LookId)99).Name, Is.EqualTo(TextId.EmeraldBack));
            Assert.That(_pictures.Get((LookId)199).Name, Is.EqualTo(TextId.GreenFelt));
        }
    }
}
