using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class FeltTextures
    {
        public const int FeltWidth = 540;
        public const int FeltHeight = 1170;

        private const float DesignWidth = 390f;
        private const float LightCenterY = 0.46f;
        private const float LightRadiusX = 0.85f;
        private const float LightRadiusY = 0.5f;
        private const float VignetteSigma = 40f;
        private const float VignetteEdgeAlpha = 0.33f;

        public static Color[] Background()
        {
            var felt = ColorRamp.Of((0f, "#237a50"), (0.38f, "#1a6241"), (0.7f, "#114830"), (0.92f, "#0a3021"), (1f, "#08271b"));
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

        private static float EdgeShadow(float distance) =>
            VignetteEdgeAlpha * Mathf.Exp(-(distance * distance) / (2f * VignetteSigma * VignetteSigma));
    }
}
