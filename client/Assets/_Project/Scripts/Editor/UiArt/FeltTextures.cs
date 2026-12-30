using System.Collections.Generic;
using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class FeltTextures
    {
        public const int FeltWidth = 540;
        public const int FeltHeight = 1170;
        public const int SwatchWidth = 216;
        public const int SwatchHeight = 302;

        private const float DesignWidth = 390f;
        private const float LightCenterY = 0.46f;
        private const float LightRadiusX = 0.85f;
        private const float LightRadiusY = 0.5f;
        private const float VignetteSigma = 40f;
        private const float VignetteEdgeAlpha = 0.33f;
        private const float SwatchLightCenterY = 0.45f;
        private const float SwatchLightRadiusY = 0.62f;
        private const float SwatchRadius = 108f;

        public static IReadOnlyDictionary<string, string[]> ColorsFromTheLightOut { get; } = new Dictionary<string, string[]>
        {
            ["green"] = new[] { "#237a50", "#1a6241", "#114830", "#0a3021", "#08271b" },
            ["wine"] = new[] { "#94384c", "#782a3c", "#521a28", "#35101a", "#260b12" },
            ["navy"] = new[] { "#36699f", "#285382", "#183759", "#0f253f", "#0a1a2e" },
            ["moss"] = new[] { "#6f7f3a", "#59692d", "#3c491d", "#273012", "#1b220c" },
            ["tobacco"] = new[] { "#926339", "#784e2a", "#53341a", "#37210f", "#27170a" },
            ["graphite"] = new[] { "#5d6d75", "#48565d", "#2f3a40", "#1e272b", "#151c1f" },
        };

        public static Color[] Background(IReadOnlyList<string> colors)
        {
            var felt = ColorRamp.Of((0f, colors[0]), (0.38f, colors[1]), (0.7f, colors[2]), (0.92f, colors[3]), (1f, colors[4]));
            var pixels = new Color[FeltWidth * FeltHeight];
            var pixelsPerPoint = FeltWidth / DesignWidth;
            for (var row = 0; row < FeltHeight; row++)
            {
                var y = FeltHeight - row - 0.5f;
                for (var column = 0; column < FeltWidth; column++)
                {
                    var x = column + 0.5f;
                    var color = felt.Sample(DistanceFromTheLight(x / FeltWidth, y / FeltHeight, LightCenterY, LightRadiusY));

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

        // The felt as an oval table: small enough for the atlas, so a shelf of felts loads no texture as large as the screen.
        public static Color[] Swatch(IReadOnlyList<string> colors, Texture2D cloth)
        {
            var felt = ColorRamp.Of((0f, colors[0]), (0.45f, colors[1]), (0.95f, colors[2]));
            var rim = new MetalRim(12f, (5f, "#e2bd66"), (5.5f, "#0a1716"), (9.5f, "#0a1716"), (10f, "#e2bd6699"), (12f, "#e2bd6699"));
            var shape = ShapeRasterizer.Rasterize(new ShapeStyle("shape", SwatchWidth, SwatchHeight, SwatchRadius, ColorRamp.Solid(Color.white)));
            var frame = ShapeRasterizer.Rasterize(new ShapeStyle("frame", SwatchWidth, SwatchHeight, SwatchRadius, ColorRamp.Solid(Color.clear), rim: rim));
            var pixels = new Color[SwatchWidth * SwatchHeight];
            for (var row = 0; row < SwatchHeight; row++)
            {
                for (var column = 0; column < SwatchWidth; column++)
                {
                    var index = row * SwatchWidth + column;
                    var fromLeft = (column + 0.5f) / SwatchWidth;
                    var fromTop = 1f - (row + 0.5f) / SwatchHeight;
                    var color = felt.Sample(DistanceFromTheLight(fromLeft, fromTop, SwatchLightCenterY, SwatchLightRadiusY));
                    color = ShapeRasterizer.Over(cloth.GetPixel(column, row), color);
                    color = ShapeRasterizer.Over(frame[index], color);
                    color.a = shape[index].a;
                    pixels[index] = color;
                }
            }

            return pixels;
        }

        private static float DistanceFromTheLight(float x, float y, float centerY, float radiusY)
        {
            var dx = (x - 0.5f) / LightRadiusX;
            var dy = (y - centerY) / radiusY;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float EdgeShadow(float distance) =>
            VignetteEdgeAlpha * Mathf.Exp(-(distance * distance) / (2f * VignetteSigma * VignetteSigma));
    }
}
