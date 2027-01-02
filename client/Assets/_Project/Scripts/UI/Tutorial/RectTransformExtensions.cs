using UnityEngine;

namespace Durak.Client.UI.Tutorial
{
    public static class RectTransformExtensions
    {
        // The covering rect is expected to have its pivot in the centre and no scale of its own.
        public static void Cover(this RectTransform rect, RectTransform target, float padding)
        {
            var scale = target.lossyScale.x / rect.parent.lossyScale.x;
            rect.SetPositionAndRotation(target.TransformPoint(target.rect.center), target.rotation);
            rect.sizeDelta = target.rect.size * scale + Vector2.one * (padding * 2f);
        }
    }
}
