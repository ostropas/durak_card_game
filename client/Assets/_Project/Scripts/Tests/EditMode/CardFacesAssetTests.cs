using Durak.Client.Gameplay.Cards;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;

namespace Durak.Client.Tests.EditMode
{
    public sealed class CardFacesAssetTests
    {
        private const string FacesPath = "Assets/_Project/Configs/UI/CardFaces.asset";

        [Test]
        public void EveryCard_HasItsOwnPicture([Values] Suit suit, [Values] Rank rank)
        {
            var face = AssetDatabase.LoadAssetAtPath<CardFaces>(FacesPath).Get(new Card(rank, suit));

            Assert.That(face.name, Is.EqualTo($"card_{suit}_{rank}".ToLowerInvariant()));
        }
    }
}
