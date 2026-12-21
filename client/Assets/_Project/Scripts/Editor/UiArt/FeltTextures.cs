using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class FeltTextures
    {
        public const int FeltWidth = 540;
        public const int FeltHeight = 1170;
        public const int NoiseSize = 256;

        private const float DesignWidth = 390f;
        private const float LightCenterY = 0.46f;
        private const float LightRadiusX = 0.85f;
        private const float LightRadiusY = 0.5f;
        private const float VignetteSigma = 40f;
        private const float VignetteEdgeAlpha = 0.33f;
        private const float NoiseAlpha = 0.1f;
        private const int NoiseSeed = 1729;

        public static Color[] Background()
        {
            var felt = ColorRamp.Of((0f, "#2a8f82"), (0.38f, "#1e776c"), (0.7f, "#135349"), (0.92f, "#0b3934"), (1f, "#082a27"));
            var pixels = new Color[FeltWidth * FeltHeight];
            var pixelsPerPoint = FeltWidth / DesignWidth;
            for (var row = 0; row < FeltHeight; row++)
            {
                var y = FeltHeight - row - 0.5f;
                for (var column = 0; column < FeltWidth; column++)
                {
                    var x = column + 0.5f;
                    var dx = (x - FeltWidth * 0.5f) / (FeltWidth * LightRadiusX);
                    var dy = (y - FeltHeight * LightCenterY) / (FeltHeight * LightRadiusY);
                    var color = felt.Sample(Mathf.Sqrt(dx * dx + dy * dy));

                    var shade = 1f;
                    shade *= 1f - EdgeShadow(x / pixelsPerPoint);
                    shade *= 1f - EdgeShadow((FeltWidth - x) / pixelsPerPoint);
                    shade *= 1f - EdgeShadow(y / pixelsPerPoint);
                    shade *= 1f - EdgeShadow((FeltHeight - y) / pixelsPerPoint);

                    pixels[row * FeltWidth + column] = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                }
            }

            return pixels;
        }

        // White noise tiles seamlessly; light and dark grains are drawn over the felt at low opacity.
        public static Color[] Noise()
        {
            var random = new System.Random(NoiseSeed);
            var pixels = new Color[NoiseSize * NoiseSize];
            for (var i = 0; i < pixels.Length; i++)
            {
                var value = (float)random.NextDouble();
                var tone = value > 0.5f ? 1f : 0f;
                pixels[i] = new Color(tone, tone, tone, Mathf.Abs(value - 0.5f) * 2f * NoiseAlpha);
            }

            return pixels;
        }

        private static float EdgeShadow(float distance) =>
            VignetteEdgeAlpha * Mathf.Exp(-(distance * distance) / (2f * VignetteSigma * VignetteSigma));
    }
}
