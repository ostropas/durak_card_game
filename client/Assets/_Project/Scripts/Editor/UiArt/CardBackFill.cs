using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class CardBackFill : IShapeFill
    {
        private const float Margin = 14f;
        private const float FrameWidth = 3f;
        private const float LatticeStep = 19f;
        private const float LineWidth = 2.5f;
        private const float LineAlpha = 0.24f;

        private readonly ColorRamp _field = ColorRamp.Of((0f, "#1f4540"), (1f, "#10302c"));
        private readonly Color _gold = Hex.Parse("#c9a24f");

        private readonly float _width;
        private readonly float _height;

        public CardBackFill(float width, float height)
        {
            _width = width;
            _height = height;
        }

        public Color Sample(float u, float v)
        {
            var x = u * _width;
            var y = v * _height;
            var toEdge = Mathf.Min(Mathf.Min(x, _width - x), Mathf.Min(y, _height - y));
            if (toEdge < Margin)
            {
                return Color.white;
            }

            if (toEdge < Margin + FrameWidth)
            {
                return _gold;
            }

            var line = Mathf.Max(Line(x + y), Line(x - y));
            return ShapeRasterizer.Over(new Color(_gold.r, _gold.g, _gold.b, LineAlpha * line), _field.Sample(v));
        }

        private static float Line(float along)
        {
            const float Diagonal = 1.41421356f;
            var distance = Mathf.Abs(Mathf.Repeat(along / Diagonal, LatticeStep) - LatticeStep / 2f);
            return Mathf.Clamp01((LineWidth + 1f) / 2f - distance);
        }
    }
}
