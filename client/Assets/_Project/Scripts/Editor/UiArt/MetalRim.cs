using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class MetalRim
    {
        private const float BottomShade = 0.22f;

        private readonly ColorRamp _profile;

        public float Width { get; }

        public MetalRim(float width, params (float DepthFromEdge, string Hex)[] profile)
        {
            Width = width;
            _profile = ColorRamp.Of(profile);
        }

        public Color Sample(float depthFromEdge, float v)
        {
            var color = _profile.Sample(depthFromEdge);
            var light = 1f - BottomShade * v;
            return new Color(color.r * light, color.g * light, color.b * light, color.a);
        }
    }
}
