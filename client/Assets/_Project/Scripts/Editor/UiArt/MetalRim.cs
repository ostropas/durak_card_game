using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class MetalRim
    {
        private const float BottomShade = 0.22f;

        private readonly ColorRamp _profile;

        public float Width { get; }

        // Profile positions are canvas units from the shape's edge inwards.
        public MetalRim(float width, params (float Depth, string Hex)[] profile)
        {
            Width = width;
            _profile = ColorRamp.Of(profile);
        }

        public Color Sample(float depth, float v)
        {
            var color = _profile.Sample(depth);
            var light = 1f - BottomShade * v;
            return new Color(color.r * light, color.g * light, color.b * light, color.a);
        }
    }
}
