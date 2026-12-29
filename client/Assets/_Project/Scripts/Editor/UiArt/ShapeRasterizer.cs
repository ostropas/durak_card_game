using UnityEngine;

namespace Durak.Client.Editor.UiArt
{
    internal static class ShapeRasterizer
    {
        private const float RimGapFade = 21f;

        public static Color[] Rasterize(ShapeStyle style)
        {
            var width = style.TextureWidth;
            var height = style.TextureHeight;
            var pixels = new Color[width * height];
            var halfWidth = style.Width * 0.5f;
            var halfHeight = style.Height * 0.5f;
            var centerX = style.Padding + halfWidth;
            var centerY = style.Padding + halfHeight;

            for (var row = 0; row < height; row++)
            {
                // Texture rows start at the bottom; the shape is laid out from the top.
                var y = height - row - 0.5f;
                for (var column = 0; column < width; column++)
                {
                    var x = column + 0.5f;
                    var px = x - centerX;
                    var py = y - centerY;
                    var distance = SignedDistanceToRoundedBox(px, py, halfWidth, halfHeight, style.Radius);

                    var v = Mathf.Clamp01((y - style.Padding) / style.Height);
                    var color = style.Fill.Sample(v);
                    if (style.HighlightWidth > 0f)
                    {
                        var shifted = SignedDistanceToRoundedBox(px, py - style.HighlightWidth, halfWidth, halfHeight, style.Radius);
                        color = Over(WithAlpha(style.Highlight, Mathf.Clamp01(0.5f + shifted)), color);
                    }

                    if (style.BorderWidth > 0f)
                    {
                        color = Over(WithAlpha(style.Border, Mathf.Clamp01(distance + style.BorderWidth + 0.5f)), color);
                    }

                    if (style.Rim != null)
                    {
                        var coverage = Mathf.Clamp01(distance + style.Rim.Width + 0.5f);
                        if (style.RimGap > 0f)
                        {
                            var fromGap = Mathf.Abs(px) - style.RimGap * 0.5f;
                            coverage *= Mathf.SmoothStep(0f, 1f, fromGap / RimGapFade);
                        }

                        color = Over(WithAlpha(style.Rim.Sample(-distance, v), coverage), color);
                    }

                    color.a *= Mathf.Clamp01(0.5f - distance);

                    if (style.Shadow.a > 0f)
                    {
                        var shadowDistance = SignedDistanceToRoundedBox(px, py - style.ShadowOffset, halfWidth, halfHeight, style.Radius);
                        var coverage = style.ShadowBlur > 0
                            ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-style.ShadowBlur, style.ShadowBlur, shadowDistance))
                            : Mathf.Clamp01(0.5f - shadowDistance);
                        color = Over(color, WithAlpha(style.Shadow, coverage));
                    }

                    pixels[row * width + column] = color;
                }
            }

            return pixels;
        }

        public static Color Over(Color top, Color bottom)
        {
            var alpha = top.a + bottom.a * (1f - top.a);
            if (alpha <= 0f)
            {
                return Color.clear;
            }

            var r = (top.r * top.a + bottom.r * bottom.a * (1f - top.a)) / alpha;
            var g = (top.g * top.a + bottom.g * bottom.a * (1f - top.a)) / alpha;
            var b = (top.b * top.a + bottom.b * bottom.a * (1f - top.a)) / alpha;
            return new Color(r, g, b, alpha);
        }

        private static Color WithAlpha(Color color, float coverage)
        {
            color.a *= coverage;
            return color;
        }

        // Negative inside.
        private static float SignedDistanceToRoundedBox(float px, float py, float halfWidth, float halfHeight, float radius)
        {
            var qx = Mathf.Abs(px) - halfWidth + radius;
            var qy = Mathf.Abs(py) - halfHeight + radius;
            var outsideX = Mathf.Max(qx, 0f);
            var outsideY = Mathf.Max(qy, 0f);
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) - radius;
        }
    }
}
