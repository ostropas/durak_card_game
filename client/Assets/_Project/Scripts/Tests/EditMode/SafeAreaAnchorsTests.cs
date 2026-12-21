using Durak.Client.UI.Layout;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class SafeAreaAnchorsTests
    {
        private static readonly Vector2 Screen = new(1000f, 2000f);
        private static readonly Rect Notched = new(20f, 60f, 940f, 1840f);

        [Test]
        public void Compute_AllEdges_InsetsEverySide()
        {
            var anchors = SafeAreaAnchors.Compute(Notched, Screen, SafeAreaEdges.All);

            Assert.That(anchors.Min.x, Is.EqualTo(0.02f).Within(1e-5f));
            Assert.That(anchors.Min.y, Is.EqualTo(0.03f).Within(1e-5f));
            Assert.That(anchors.Max.x, Is.EqualTo(0.96f).Within(1e-5f));
            Assert.That(anchors.Max.y, Is.EqualTo(0.95f).Within(1e-5f));
        }

        [Test]
        public void Compute_TopOnly_LeavesOtherSidesAtTheScreenEdge()
        {
            var anchors = SafeAreaAnchors.Compute(Notched, Screen, SafeAreaEdges.Top);

            Assert.That(anchors.Min, Is.EqualTo(Vector2.zero));
            Assert.That(anchors.Max.x, Is.EqualTo(1f));
            Assert.That(anchors.Max.y, Is.EqualTo(0.95f).Within(1e-5f));
        }

        [Test]
        public void Compute_None_CoversTheWholeScreen()
        {
            var anchors = SafeAreaAnchors.Compute(Notched, Screen, SafeAreaEdges.None);

            Assert.That(anchors.Min, Is.EqualTo(Vector2.zero));
            Assert.That(anchors.Max, Is.EqualTo(Vector2.one));
        }
    }
}
