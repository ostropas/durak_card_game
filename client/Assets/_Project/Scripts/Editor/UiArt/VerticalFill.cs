using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class VerticalFill : IShapeFill
    {
        private readonly ColorRamp _ramp;

        public VerticalFill(ColorRamp ramp) => _ramp = ramp;

        public Color Sample(float u, float v) => _ramp.Sample(v);
    }
}
