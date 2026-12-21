using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class RadialFill : IShapeFill
    {
        private readonly ColorRamp _ramp;
        private readonly Vector2 _center;
        private readonly Vector2 _radius;

        public RadialFill(ColorRamp ramp, Vector2 center, Vector2 radius)
        {
            _ramp = ramp;
            _center = center;
            _radius = radius;
        }

        public Color Sample(float u, float v)
        {
            var dx = (u - _center.x) / _radius.x;
            var dy = (v - _center.y) / _radius.y;
            return _ramp.Sample(Mathf.Sqrt(dx * dx + dy * dy));
        }
    }
}
