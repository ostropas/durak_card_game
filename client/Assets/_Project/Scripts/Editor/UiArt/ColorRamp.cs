using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal sealed class ColorRamp
    {
        private readonly float[] _positions;
        private readonly Color[] _colors;

        private ColorRamp(float[] positions, Color[] colors)
        {
            _positions = positions;
            _colors = colors;
        }

        public static ColorRamp Solid(Color color) => new(new[] { 0f }, new[] { color });

        public static ColorRamp Of(params (float Position, string Hex)[] stops)
        {
            var positions = new float[stops.Length];
            var colors = new Color[stops.Length];
            for (var i = 0; i < stops.Length; i++)
            {
                positions[i] = stops[i].Position;
                colors[i] = Hex.Parse(stops[i].Hex);
            }

            return new ColorRamp(positions, colors);
        }

        public Color Sample(float t)
        {
            if (t <= _positions[0])
            {
                return _colors[0];
            }

            for (var i = 1; i < _positions.Length; i++)
            {
                if (t <= _positions[i])
                {
                    var local = Mathf.InverseLerp(_positions[i - 1], _positions[i], t);
                    return Color.Lerp(_colors[i - 1], _colors[i], local);
                }
            }

            return _colors[_colors.Length - 1];
        }
    }
}
