using UnityEngine;
using UnityEngine.Assertions;

namespace Durak.Client.UI.Tutorial
{
    public static class RectTransformExtensions
    {
        public static void Cover(this RectTransform rect, RectTransform target, float padding)
        {
            Assert.IsTrue(rect.pivot == Vector2.one / 2f, "The covering rect needs its pivot in the centre");
            Assert.IsTrue(rect.localScale == Vector3.one, "The covering rect needs no scale of its own");

            var scale = target.lossyScale.x / rect.parent.lossyScale.x;
            rect.SetPositionAndRotation(target.TransformPoint(target.rect.center), target.rotation);
            rect.sizeDelta = target.rect.size * scale + Vector2.one * (padding * 2f);
        }
    }
}
